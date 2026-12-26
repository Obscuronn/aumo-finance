package com.aumo.api.plugins

import com.aumo.application.ports.TokenVerifier
import io.ktor.server.application.Application

fun Application.configureSecurity(tokenVerifier: TokenVerifier) {
    // Tempatkan konfigurasi JWT Bearer & validasi Google token di sini
    val unusedTokenVerifier = tokenVerifier
}
