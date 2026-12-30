# Runtime behavior

[English](runtime.md) · [Русский](../ru/runtime.md) · [Documentation](README.md)

- An exception in a page is contained: the navigation keeps working and the page offers a retry. The page recovers on navigation.
- When the connection drops, a reconnection dialog shows the next attempt. Paused circuits can be resumed.
- After navigation, focus moves to the page heading.
- Layouts honor safe-area insets, coarse pointers and `prefers-reduced-motion`.

## Freshness

Blocks can reload in three situations.

1. After a successful or failed `Act` action, or after a successful `Form` save, when refresh is enabled. A declined or cancelled action requests no refresh.
2. When the user presses the refresh stamp in `PageHead`.
3. Every `AutoRefreshInterval`, for `Listing` with `Live`, for `AutoRefresh`, and for the counters in the navigation, only while the browser tab is visible.

`CurrentPage` continues with independent handlers after a failed or cancelled refresh and warns about incomplete synchronization. The original action result is preserved. See [Actions](actions.md).

`AutoRefreshInterval` must represent 1 through 4294967294 whole milliseconds. A temporary visibility check failure is logged and skips that tick. A disconnected JS runtime stops the loop. Disposal prevents a pending visibility check from starting a callback.

## Failures

`Listing` keeps existing rows while a reload is pending and handles load errors locally. Badges handle their own count failures. `Act` reports action failures as described in [Error messages](errors.md). An arbitrary `AutoRefresh.OnTick` callback has its own error contract. An unhandled exception is dispatched to the component error boundary and stops that timer.
