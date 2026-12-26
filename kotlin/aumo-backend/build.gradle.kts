plugins {
    kotlin("jvm") version "2.1.0"
}

dependencies {
    implementation(project(":au-domain"))
    implementation(project(":au-application"))
    implementation(project(":au-infrastructure"))
}
