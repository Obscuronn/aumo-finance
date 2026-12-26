package com.aumo.api.plugins

import com.aumo.api.routes.healthRoutes
import com.aumo.application.usecase.GetCurrentUserUseCase
import io.ktor.server.application.Application
import io.ktor.server.routing.routing

fun Application.configureRouting(getCurrentUserUseCase: GetCurrentUserUseCase) {
    routing {
        healthRoutes(getCurrentUserUseCase)
    }
}
