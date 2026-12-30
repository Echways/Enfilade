window.enfilade = {
    visible: () => document.visibilityState === "visible",
    zone: () => Intl.DateTimeFormat().resolvedOptions().timeZone,
    catalogSettled: async panel => {
        // Flush the new state before querying its transition.
        getComputedStyle(panel).gridTemplateRows;
        const height = panel.getAnimations().find(animation => animation.transitionProperty === "grid-template-rows");
        await height?.finished.catch(() => {});
    },
    followMark: nav => {
        const mark = nav.querySelector(".mark");
        let frame = 0;
        let stopped = false;
        const place = () => {
            frame = 0;
            const link = nav.querySelector("a.active");
            mark.classList.toggle("placed", Boolean(link));
            if (!link) {
                return;
            }
            mark.style.setProperty("--x", `${link.offsetLeft}px`);
            mark.style.setProperty("--y", `${link.offsetTop}px`);
            mark.style.setProperty("--w", `${link.offsetWidth}px`);
            mark.style.setProperty("--h", `${link.offsetHeight}px`);
            if (nav.scrollWidth > nav.clientWidth) {
                nav.scrollTo({ left: link.offsetLeft - (nav.clientWidth - link.offsetWidth) / 2, behavior: "smooth" });
            }
        };
        const schedule = () => {
            if (!stopped && !frame) {
                frame = requestAnimationFrame(place);
            }
        };
        const mutations = new MutationObserver(schedule);
        const resizes = new ResizeObserver(schedule);
        place();
        requestAnimationFrame(() => mark.classList.add("moving"));
        mutations.observe(nav, { subtree: true, attributeFilter: ["class"] });
        resizes.observe(nav);
        nav.addEventListener("transitionend", schedule);
        document.fonts.ready.then(schedule);
        return {
            stop: () => {
                stopped = true;
                cancelAnimationFrame(frame);
                mutations.disconnect();
                resizes.disconnect();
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

    const retryWhenVisible = async () => {
        if (document.visibilityState === "visible") {
            await retry();
        }
    };

    const retry = async () => {
        document.removeEventListener("visibilitychange", retryWhenVisible);
        try {
            if (await Blazor.reconnect() || await Blazor.resumeCircuit()) {
                modal.close();
            } else {
                location.reload();
            }
        } catch {
            document.addEventListener("visibilitychange", retryWhenVisible);
        }
    };

    const resume = async () => {
        try {
            if (!await Blazor.resumeCircuit()) {
                location.reload();
            }
        } catch {
            modal.classList.replace("components-reconnect-paused", "components-reconnect-resume-failed");
            announce("resume-failed");
        }
    };

    modal?.addEventListener("components-reconnect-state-changed", ({ detail }) => {
        if (!modal.open && ["show", "failed", "paused", "resume-failed"].includes(detail.state)) {
            modal.showModal();
        }
        announce(detail.state);
        if (detail.state === "hide") {
            modal.close();
        } else if (detail.state === "failed") {
            document.addEventListener("visibilitychange", retryWhenVisible);
        } else if (detail.state === "rejected") {
            location.reload();
        }
    });

    modal?.addEventListener("cancel", event => event.preventDefault());

    document.addEventListener("click", ({ target }) => {
        const action = target.closest?.("[data-link]")?.dataset.link;
        if (action === "retry") {
            retry();
        } else if (action === "resume") {
            resume();
        } else if (action === "reload") {
            location.reload();
        }
    });
})();
