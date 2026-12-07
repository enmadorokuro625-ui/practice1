"use strict";

const today = () => {
    const d = new Date();
    return [d.getFullYear(), d.getMonth() + 1, d.getDate()].map(x => String(x).padStart(2, "0")).join("-");
};

async function api(path, method = "GET", data = null) {
    const init = { method };
    if (data) Object.assign(init, {
        headers: { "Content-Type": "application/json" },
        body: JSON.stringify(data)
    });
    const res = await fetch("/api/" + path, init);
    if (res.status === 204) return null;
    const value = await res.json().catch(() => null);
    if (!res.ok) {
        const validation = value?.errors && Object.values(value.errors).flat().join(" ");
        throw new Error(value?.detail || validation || value?.title || ("HTTP " + res.status));
    }
    return value;
}

Vue.createApp({
    data: () => ({
        tabs: [{ id: "activities", label: "Активности" }, { id: "programs", label: "Программы" }, { id: "exercises", label: "Упражнения" }],
        view: "activities", programs: [], exercises: [], activities: [],
        program: {}, exercise: {}, activity: {}, filter: "all", day: today(), month: today().slice(0, 7),
        summary: null, error: "", busy: false, activityRefresh: 0
    }),
    computed: {
        exerciseLocked() {
            return this.activity.id && this.exercises.some(x => x.id === this.activity.exerciseId && !x.isActive);
        },
        exerciseChoices() {
            return this.exerciseLocked
                ? this.exercises.filter(x => x.id === this.activity.exerciseId)
                : this.exercises.filter(x => x.isActive);
        },
        summaryLabel() {
            return { yellow: "Низкая активность", green: "Активность в норме", red: "Высокая активность" }[this.summary.color];
        }
    },
    mounted() {
        for (const tab of this.tabs) this.reset(tab.id);
        this.guard(this.refresh);
    },
    methods: {
        async guard(fn) {
            this.error = "";
            try { await fn(); }
            catch (e) { this.error = e.message; }
        },
        async refresh() {
            [this.programs, this.exercises] = await Promise.all([api("programs"), api("exercises")]);
            await this.refreshActivities();
        },
        async refreshActivities() {
            const generation = ++this.activityRefresh;
            const key = this.filter;
            const date = this.day;
            const value = key === "date" ? date : key === "month" ? this.month : "";
            const filter = value ? ("?" + key + "=" + encodeURIComponent(value)) : "";
            const [activities, summary] = await Promise.all([
                api("activities" + filter),
                key === "date" && value ? api("activities/summary?date=" + encodeURIComponent(date)) : null
            ]);
            if (generation === this.activityRefresh) {
                this.activities = activities;
                this.summary = summary;
            }
        },
        formatDate(iso) { return iso.split("-").reverse().join("."); },
        programName(id) { return this.programs.find(x => x.id === id)?.name || "#" + id; },
        exerciseName(id) { return this.exercises.find(x => x.id === id)?.name || "#" + id; },
        switchTab(id) { this.view = id; this.error = ""; },
        key(kind) { return { programs: "program", exercises: "exercise", activities: "activity" }[kind]; },
        reset(kind) {
            this[this.key(kind)] = {
                programs: { name: "", type: "", isActive: true },
                exercises: { name: "", programId: "", isActive: true },
                activities: { date: this.filter === "date" && this.day ? this.day : today(), minutes: "", notes: "", exerciseId: "" }
            }[kind];
        },
        edit(kind, item) {
            this.error = "";
            this[this.key(kind)] = { ...item };
        },
        async save(kind, data) {
            if (this.busy) return;
            this.busy = true;
            await this.guard(async () => {
                const { id, ...body } = data;
                await api(id ? kind + "/" + id : kind, id ? "PUT" : "POST", body);
                this.reset(kind);
                await this.refresh();
            });
            this.busy = false;
        },
        async remove(kind, id) {
            if (!window.confirm("Удалить запись?")) return;
            await this.guard(async () => {
                await api(kind + "/" + id, "DELETE");
                if (this[this.key(kind)].id === id) this.reset(kind);
                await this.refresh();
            });
        }
    }
}).mount("#app");
