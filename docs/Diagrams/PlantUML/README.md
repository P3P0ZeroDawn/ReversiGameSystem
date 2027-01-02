# Diagramas editables

Esta carpeta contiene las fuentes de las 80 vistas de implementación, el modelo
de dominio, los casos de uso y el despliegue. Los modelos y respaldos de Enterprise
Architect se conservan. La figura del esquema físico de BD se mantiene por separado.

Las vistas conservan los tipos y relaciones del modelo actualizado. Las clases
parciales se representan una sola vez por vista. Se muestran campos, propiedades,
operaciones públicas e internas y anulaciones protegidas; se omiten constructores
y ayudantes privados. En código generado se omiten los respaldos de propiedades
y los accesores individuales de los recursos de texto.

Los paquetes del diagrama de casos de uso agrupan funciones para facilitar la
lectura. El nombre en cursiva de «Usuario del juego» indica un actor abstracto.
Jugador e Invitado heredan sus casos comunes; el correo usa notación rectangular
de actor. Las flechas de las asociaciones de implementación apuntan del propietario
del campo a su tipo, con el rol y la multiplicidad junto al extremo referenciado.
Los enlaces ocultos de algunas fuentes solo orientan la distribución visual.

Para regenerar las figuras se necesita Java 17 y el JAR oficial de
[PlantUML 1.2025.2](https://github.com/plantuml/plantuml/releases/tag/v1.2025.2),
versión utilizada para comprobar las exportaciones. Desde la raíz del repositorio:

```powershell
.\docs\Diagrams\PlantUML\Render-Diagrams.ps1 `
    -PlantUmlJar 'C:\Herramientas\plantuml-1.2025.2.jar'
```

El script genera SVG y PNG en `docs/Project Specs/Documentación`. El documento
inserta los SVG mediante enlaces relativos de Obsidian, conservando nombres con
espacios y acentos. Los PNG quedan disponibles para herramientas que los requieran.
Tras modificar una fuente, revisar la exportación antes de publicar el cambio.
