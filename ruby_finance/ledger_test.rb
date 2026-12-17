require "bigdecimal"

class LedgerError < StandardError; end

class MiniLedger
  attr_reader :balances, :entries

  def initialize(initial_balances = {})
    @balances = {}
    initial_balances.each do |account, amount|
      @balances[account.to_s] = to_money(amount)
    end
    @entries = []
    @processed_keys = {}
  end

  def balance_of(account)
    @balances.fetch(account.to_s, BigDecimal("0"))
  end

  def transfer(from_account:, to_account:, amount:, idempotency_key:)
    raise ArgumentError, "idempotency_key wajib diisi" if idempotency_key.to_s.strip.empty?

    if @processed_keys.key?(idempotency_key)
      return { status: :duplicate_ignored, entry: @processed_keys[idempotency_key] }
    end

    from = from_account.to_s
    to = to_account.to_s
    raise LedgerError, "Akun asal dan tujuan tidak boleh sama" if from == to

    money = to_money(amount)
    raise LedgerError, "Nominal harus lebih besar dari 0" if money <= BigDecimal("0")

    # Snapshot state sebelum mutasi untuk simulasi rollback atomik
    snapshot_balances = @balances.each_with_object({}) { |(k, v), h| h[k] = v }
    snapshot_entries = @entries.dup

    begin
      current_from = balance_of(from)
      current_to = balance_of(to)

      raise LedgerError, "Saldo #{from} tidak mencukupi" if current_from < money

      # Double-entry: kredit/keluar dari akun asal, debit/masuk ke akun tujuan
      @balances[from] = current_from - money
      @balances[to] = current_to + money

      record = {
        idempotency_key: idempotency_key,
        from: from,
        to: to,
        amount: money,
        posted_at: Time.now.utc.iso8601
      }

      @entries << record
      @processed_keys[idempotency_key] = record

      { status: :posted, entry: record }
    rescue StandardError
      @balances = snapshot_balances
      @entries = snapshot_entries
      raise
    end
  end

  private

  def to_money(val)
    case val
    when BigDecimal
      val
    when Integer
      BigDecimal(val)
    when String
      BigDecimal(val.strip)
    else
      raise ArgumentError, "Tipe nominal tidak didukung (#{val.class}); gunakan String/Integer/BigDecimal"
    end
  end
end

# --- Uji coba langsung ---
ledger = MiniLedger.new(kas_utama: "1000000.00", beban_operasional: "0.00")

puts "1. Transfer valid dengan presisi desimal:"
res1 = ledger.transfer(
  from_account: "kas_utama",
  to_account: "beban_operasional",
  amount: "125500.75",
  idempotency_key: "trx-001"
)
puts "   Hasil: #{res1[:status]} | Nominal: #{res1[:entry][:amount].to_s("F")}"
puts "   Saldo kas_utama: #{ledger.balance_of("kas_utama").to_s("F")}"
puts "   Saldo beban_operasional: #{ledger.balance_of("beban_operasional").to_s("F")}"

puts "\n2. Percobaan transaksi ganda (idempotency_key sama):"
res2 = ledger.transfer(
  from_account: "kas_utama",
  to_account: "beban_operasional",
  amount: "125500.75",
  idempotency_key: "trx-001"
)
puts "   Hasil: #{res2[:status]} | Jumlah jurnal tercatat: #{ledger.entries.size}"

puts "\n3. Percobaan transfer melebihi saldo (harus rollback & saldo tetap):"
begin
  ledger.transfer(
    from_account: "kas_utama",
    to_account: "beban_operasional",
    amount: "9999999.00",
    idempotency_key: "trx-002"
  )
rescue LedgerError => e
  puts "   Tertolak sesuai aturan: #{e.message}"
  puts "   Saldo kas_utama tetap: #{ledger.balance_of("kas_utama").to_s("F")}"
end