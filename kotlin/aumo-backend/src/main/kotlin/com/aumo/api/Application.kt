package com.aumo.api

import com.aumo.api.plugins.configureRouting
import com.aumo.api.plugins.configureSecurity
import com.aumo.api.plugins.configureSerialization
import com.aumo.application.usecase.GetCurrentUserUseCase
import com.aumo.infrastructure.auth.GoogleTokenVerifier
import io.ktor.server.application.Application
import io.ktor.server.engine.embeddedServer
import io.ktor.server.netty.Netty

fun main() {
    embeddedServer(Netty, port = 8080, host = "0.0.0.0", module = Application::module)
        .start(wait = true)
}

fun Application.module() {
    val tokenVerifier = GoogleTokenVerifier()
    val getCurrentUser = GetCurrentUserUseCase()

    configureSerialization()
    configureSecurity(tokenVerifier)
    configureRouting(getCurrentUser)
}
