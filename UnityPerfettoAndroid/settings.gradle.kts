pluginManagement {
    repositories {
        google {
            content {
                includeGroupByRegex("com\\.android.*")
                includeGroupByRegex("com\\.google.*")
                includeGroupByRegex("androidx.*")
            }
        }
        mavenCentral()
        gradlePluginPortal()
    }
}
plugins {
    id("org.gradle.toolchains.foojay-resolver-convention") version "1.0.0"
}
// Resolve optional UaaL location early for flatDir repo / module include.
val unityLibraryDirPropForRepos = providers.gradleProperty("unityLibraryDir").orNull?.let { file(it) }
val unityLibraryDirForRepos = when {
    unityLibraryDirPropForRepos != null && unityLibraryDirPropForRepos.isDirectory -> unityLibraryDirPropForRepos
    file("unityLibraryExport/unityLibrary").isDirectory -> file("unityLibraryExport/unityLibrary")
    file("unityLibraryExport").isDirectory -> file("unityLibraryExport")
    else -> file("unityLibraryExport/unityLibrary")
}

dependencyResolutionManagement {
    repositoriesMode.set(RepositoriesMode.FAIL_ON_PROJECT_REPOS)
    repositories {
        google()
        mavenCentral()
        // Required by Unity-exported unityLibrary (local .aar/.jar in libs).
        flatDir {
            dirs("${unityLibraryDirForRepos}/libs")
        }
    }
}

rootProject.name = "UnityPerfetto"
include(":app")
include(":perfetto-bindings")

// Optional Unity as a Library export (generated from UnityPerfettoMono).
// Default export path: UnityPerfettoAndroid/unityLibraryExport (or set -PunityLibraryDir=<path-to-unityLibrary-module>).
// Accepts either the unityLibrary module dir itself, or the export root containing unityLibrary/.
val unityLibraryDir = unityLibraryDirForRepos

if (unityLibraryDir.isDirectory) {
    include(":unityLibrary")
    project(":unityLibrary").projectDir = unityLibraryDir
    // Unity exports sometimes include :unityLibrary:xrmanifest.androidlib; include if present.
    val xrManifest = unityLibraryDir.resolve("xrmanifest.androidlib")
    if (xrManifest.isDirectory) {
        include(":unityLibrary:xrmanifest.androidlib")
    }
    println("[UnityPerfetto] Including Unity as a Library from: ${unityLibraryDir.absolutePath}")

    // Unity's exported build.gradle reads unity.* properties (SDK/NDK paths, abiFilters,
    // streaming assets, etc.) from its own gradle.properties. Forward them as root project
    // extra properties so the host build does not duplicate machine-specific paths.
    val unityExportProps = unityLibraryDir.parentFile.resolve("gradle.properties")
    if (unityExportProps.isFile) {
        gradle.projectsLoaded {
            unityExportProps.forEachLine { line ->
                val trimmed = line.trim()
                if (trimmed.isEmpty() || trimmed.startsWith("#")) return@forEachLine
                val idx = trimmed.indexOf('=')
                if (idx > 0) {
                    rootProject.extra[trimmed.substring(0, idx).trim()] = trimmed.substring(idx + 1).trim()
                }
            }
        }
    }
} else {
    println("[UnityPerfetto] unityLibrary not found at ${unityLibraryDir.absolutePath} (skipping UaaL integration). Export from UnityPerfettoMono via UnityPerfetto/UaaL/Export Android Gradle Project.")
}
 