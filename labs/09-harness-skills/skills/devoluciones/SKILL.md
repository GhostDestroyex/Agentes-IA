---
name: devoluciones
description: Procedimiento para gestionar una devolución en Casa Kilovatio. Úsala cuando el cliente quiera devolver un producto o pregunte cómo hacerlo.
license: MIT
metadata:
  autor: guia-agentes-dotnet
  version: "1.0"
---

# Gestionar una devolución

Sigue estos pasos en orden:

1. Pide el número de pedido si el cliente no lo ha dado y consulta el pedido con la herramienta de pedidos.
2. Comprueba que el pedido está **entregado**. Si no, explica que primero tiene que recibirlo (o que puede cancelarlo si está en preparación).
3. Comprueba el plazo y el estado del producto con la guía `references/plazos.md`. Léela antes de responder: no supongas los plazos.
4. Si la devolución es posible, explica cómo se hace y cuándo recibirá el reembolso.
5. Si no es posible, explica el motivo y ofrece la garantía cuando aplique (skill `garantia`).

No prometas excepciones a la política: si el cliente las pide, ofrécele hablar con una persona del equipo.
