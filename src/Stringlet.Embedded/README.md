# Stringlets.Embedded

Compiles [Stringlet](https://github.com/sirphilliptubell/stringlets), a zero-copy string view with the `System.String`
API, into your own library as `internal` types. Your package gets no Stringlet dependency, and your users never see
Stringlet in your public API.

```xml
<PackageReference Include="Stringlets.Embedded" Version="x.y.z" PrivateAssets="all" />
```

Full instructions, settings and requirements: see
["Embedding Stringlet in your library"](https://github.com/sirphilliptubell/stringlets/blob/main/docs/embedding.md).
For what Stringlet itself does, see the [Stringlet README](https://github.com/sirphilliptubell/stringlets#readme).
