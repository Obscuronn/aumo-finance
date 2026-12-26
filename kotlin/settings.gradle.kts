pluginManagement {
    repositories {
        gradlePluginPortal()
        mavenCentral()
    }
}

rootProject.name = "aumo-backend-ktor"

include(
    "au-domain",
    "au-application",
    "au-infrastructure",
    "aumo-backend",
    "aumo-backend-test"
)
