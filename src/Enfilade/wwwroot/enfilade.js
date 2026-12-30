window.enfilade = {
    visible: () => document.visibilityState === "visible",
    zone: () => Intl.DateTimeFormat().resolvedOptions().timeZone,
    catalogSettled: async panel => {
        // Flush the new state before querying its transition.
        getComputedStyle(panel).gridTemplateRows;
        const height = panel.getAnimations?.().find(animation => animation.transitionProperty === "grid-template-rows");
        await height?.finished?.catch(() => {});
    },
    followMark: nav => {
        const mark = nav.querySelector(".mark");
        let frame = 0;
        let stopped = false;
        let movingFrame = 0;
        const motion = window.matchMedia?.("(prefers-reduced-motion: reduce)");
        const updateMotion = () => {
            if (!stopped) mark.classList.toggle("moving", !motion?.matches);
        };
        const place = () => {
            frame = 0;
            if (stopped) return;
            const link = nav.querySelector("a.active");
            mark.classList.toggle("placed", Boolean(link));
            if (!link) {
                return;
            }
            const bounds = nav.getBoundingClientRect();
            const item = link.getBoundingClientRect();
            const x = item.left - bounds.left - nav.clientLeft + nav.scrollLeft;
            const y = item.top - bounds.top - nav.clientTop + nav.scrollTop;
            mark.style.setProperty("--x", `${x}px`);
            mark.style.setProperty("--y", `${y}px`);
            mark.style.setProperty("--w", `${item.width}px`);
            mark.style.setProperty("--h", `${item.height}px`);
            if (nav.scrollWidth > nav.clientWidth) {
                const left = x - (nav.clientWidth - item.width) / 2;
                if (typeof nav.scrollTo === "function") {
                    try {
                        nav.scrollTo({ left, behavior: motion?.matches ? "instant" : "smooth" });
                    } catch {
                        nav.scrollLeft = left;
                    }
                } else {
                    nav.scrollLeft = left;
                }
            }
        };
        const schedule = () => {
            if (!stopped && !frame) {
                frame = requestAnimationFrame(place);
            }
        };
        const mutations = typeof MutationObserver === "function" ? new MutationObserver(schedule) : null;
        const resizes = typeof ResizeObserver === "function" ? new ResizeObserver(schedule) : null;
        const changed = () => {
            updateMotion();
            schedule();
        };
        mark.classList.remove("moving");
        place();
        movingFrame = requestAnimationFrame(updateMotion);
        mutations?.observe(nav, { subtree: true, attributeFilter: ["class"] });
        resizes?.observe(nav);
        if (!resizes) window.addEventListener("resize", schedule);
        if (!mutations) nav.addEventListener("click", schedule);
        motion?.addEventListener?.("change", changed);
        nav.addEventListener("transitionend", schedule);
        document.fonts?.ready?.then(schedule);
        return {
            stop: () => {
                if (stopped) return;
                stopped = true;
                cancelAnimationFrame(frame);
                cancelAnimationFrame(movingFrame);
                mutations?.disconnect();
                resizes?.disconnect();
                window.removeEventListener("resize", schedule);
                nav.removeEventListener("click", schedule);
                motion?.removeEventListener?.("change", changed);
                nav.removeEventListener("transitionend", schedule);
            },
        };
    },
};

(() => {
    const modal = document.getElementById("components-reconnect-modal");

    const announce = state => {
        const status = modal.querySelector("[role=status]");
        const message = {
            show: ".wire-show",
            failed: ".wire-failed",
            paused: ".wire-paused",
            "resume-failed": ".wire-resume-failed",
        }[state];
        if (message) {
            const text = modal.querySelector(`p${message}`).textContent;
            if (status.textContent !== text) status.textContent = text;
        } else if (state === "hide") {
            status.textContent = "";
        }
    };

    let period = 0;
    let running = false;

    const retryWhenVisible = () => {
        if (document.visibilityState === "visible") {
            void recover(false);
        }
    };

    const clear = () => document.removeEventListener("visibilitychange", retryWhenVisible);
    const finish = () => {
        period++;
        running = false;
        clear();
        announce("hide");
        modal.close();
    };

    const recover = async resuming => {
        if (!modal.open || running) return;
        const current = period;
        running = true;
        clear();
        try {
            let connected = !resuming && await Blazor.reconnect();
            if (current !== period) return;
            if (!connected) connected = await Blazor.resumeCircuit();
            if (current !== period) return;
            if (connected) finish();
            else location.reload();
        } catch {
            if (current !== period) return;
            if (resuming) {
                modal.classList.replace("components-reconnect-paused", "components-reconnect-resume-failed");
                announce("resume-failed");
            } else {
                document.addEventListener("visibilitychange", retryWhenVisible);
            }
        } finally {
            if (current === period) running = false;
        }
    };

    modal?.addEventListener("components-reconnect-state-changed", ({ detail }) => {
        if (!modal.open && ["show", "failed", "paused", "resume-failed"].includes(detail.state)) {
            modal.showModal();
        }
        announce(detail.state);
        if (detail.state === "hide") {
            finish();
        } else if (detail.state === "failed" && !running) {
            document.addEventListener("visibilitychange", retryWhenVisible);
        } else if (detail.state === "paused" || detail.state === "resume-failed") {
            clear();
        } else if (detail.state === "rejected") {
            period++;
            clear();
            location.reload();
        }
    });

    modal?.addEventListener("cancel", event => event.preventDefault());

    document.addEventListener("click", ({ target }) => {
        const action = target.closest?.("[data-link]")?.dataset.link;
        if (action === "retry") {
            void recover(false);
        } else if (action === "resume") {
            void recover(true);
        } else if (action === "reload") {
            location.reload();
        }
    });
})();
