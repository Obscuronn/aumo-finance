package com.aumo.api.routes

import com.aumo.application.usecase.GetCurrentUserUseCase
import io.ktor.http.HttpStatusCode
import io.ktor.server.response.respond
import io.ktor.server.routing.Route
import io.ktor.server.routing.get
import io.ktor.server.routing.route

fun Route.healthRoutes(getCurrentUser: GetCurrentUserUseCase) {
    route("/health") {
        get {
            call.respond(HttpStatusCode.OK, mapOf("status" to "ok"))
        }
    }
    val _ = getCurrentUser
}
