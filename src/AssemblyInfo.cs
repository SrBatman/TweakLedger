using System.Reflection;
using TweakLedger.Core;

// Lo que Windows muestra del ejecutable (Propiedades > Detalles, Administrador de tareas) y lo que los servicios de
// firma de código exigen para identificar lo que firman. Sin estos atributos el ejecutable salía sin nombre y con la
// versión 0.0.0.0. Todo sale de AppInfo, para que no pueda declarar una versión distinta de la que enseña la ventana.
[assembly: AssemblyTitle(AppInfo.Name)]
[assembly: AssemblyProduct(AppInfo.Name)]
[assembly: AssemblyDescription("Optimizador de Windows para jugar, de código abierto")]
[assembly: AssemblyCompany("TweakLedger contributors")]
[assembly: AssemblyCopyright("Copyright (c) 2026 TweakLedger contributors. Licencia MIT.")]
[assembly: AssemblyVersion(AppInfo.Version + ".0")]
[assembly: AssemblyFileVersion(AppInfo.Version + ".0")]
[assembly: AssemblyInformationalVersion(AppInfo.Version)]
