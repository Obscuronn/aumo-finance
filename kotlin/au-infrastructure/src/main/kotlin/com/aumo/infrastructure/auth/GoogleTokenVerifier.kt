package com.aumo.infrastructure.auth

import com.aumo.application.ports.TokenVerifier
import com.aumo.domain.model.UserId

class GoogleTokenVerifier : TokenVerifier {
    override suspend fun verifyGoogleIdToken(idToken: String): UserId? {
        if (idToken.isBlank()) return null
        // TODO: sambungkan ke Google ID Token verification SDK
        return UserId("google-subject-placeholder")
    }
}
