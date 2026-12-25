package com.aumo.application.usecase

import com.aumo.domain.model.UserId

class GetCurrentUserUseCase {
    fun execute(userId: UserId): Map<String, String> =
        mapOf("userId" to userId.value)
}
