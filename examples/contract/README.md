# The library without its DLL

This example builds once `glimmerfx.contract.json` lies in this folder. The file comes out of the library's package, so it is not in the repository:

```
kiln library add glimmerfx-0.1.1.kiln --out examples/contract/glimmerfx.contract.json
```

In a checkout of this repository `tools/both.sh` builds the library and puts it here. How a contract works: [docs/contract.md](../../docs/contract.md).
