package com.aumo.application.ports

import com.aumo.domain.model.UserId

interface TokenVerifier {
    suspend fun verifyGoogleIdToken(idToken: String): UserId?
}
