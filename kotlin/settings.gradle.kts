plugins {
    kotlin("jvm") version "2.1.0" apply false
}

pluginManagement {
    repositories {
        gradlePluginPortal()
        mavenCentral()
        google()
    }
}

dependencyResolutionManagement {
    repositoriesMode.set(RepositoriesMode.FAIL_ON_PROJECT_REPOS)
    repositories {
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
