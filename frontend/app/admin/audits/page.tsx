"use client";

import { useCallback, useEffect, useState } from "react";
import { Badge } from "@/components/ui/badge";
import { Button } from "@/components/ui/button";
import { apiFetch } from "@/lib/csrf";

type AuditRun = {
    id: number;
    startedUtc: string;
    completedUtc: string | null;
    status: "Running" | "Completed" | "Failed";
    imagesChecked: number;
    imagesFlagged: number;
    providerCalls: number;
    thresholdPercent: number;
    error: string | null;
};

type FlaggedProduct = {
    id: number;
    name: string;
    imageUrl: string | null;
    highestMatchPercent: number | null;
    flaggedUtc: string | null;
};

type Match = {
    provider: string;
    matchPercent: number;
    imageUrl: string | null;
    sourcePageUrl: string | null;
    title: string | null;
    domain: string | null;
};

type ProductHistory = {
    history: { id: number; checkedUtc: string; status: string; highestMatchPercent: number; matches: Match[] }[];
};

export default function AdminAuditsPage() {
    const [runs, setRuns] = useState<AuditRun[] | null>(null);
    const [flagged, setFlagged] = useState<FlaggedProduct[]>([]);
    const [matches, setMatches] = useState<Record<number, Match[]>>({});

    const load = useCallback(async () => {
        const [runsRes, flaggedRes] = await Promise.all([
            fetch("/api/admin/audits/runs"),
            fetch("/api/admin/audits/flagged"),
        ]);
        setRuns(runsRes.ok ? await runsRes.json() : []);
        setFlagged(flaggedRes.ok ? await flaggedRes.json() : []);
    }, []);

    useEffect(() => {
        // eslint-disable-next-line react-hooks/set-state-in-effect
        load();
    }, [load]);

    async function showMatches(productId: number) {
        const res = await fetch(`/api/admin/audits/products/${productId}`);
        if (!res.ok) return;
        const data: ProductHistory = await res.json();
        setMatches((m) => ({ ...m, [productId]: data.history[0]?.matches ?? [] }));
    }

    async function clear(productId: number) {
        const reason = window.prompt("Why is this a false positive? (recorded in the audit log)");
        if (!reason?.trim()) return;
        const res = await apiFetch(`/api/admin/audits/products/${productId}/clear`, {
            method: "POST",
            headers: { "Content-Type": "application/json" },
            body: JSON.stringify({ reason }),
        });
        if (res.ok) await load();
    }

    if (runs === null) {
        return <p className="text-muted-foreground">Loading...</p>;
    }

    return (
        <>
            <h2 className="font-heading text-xl text-foreground">Flagged products ({flagged.length})</h2>
            <p className="mt-1 text-sm text-muted-foreground">
                Flagged products are hidden from the storefront and can&apos;t be ordered until cleared.
            </p>
            <ul className="mt-4 divide-y divide-border">
                {flagged.map((p) => (
                    <li key={p.id} className="py-4">
                        <div className="flex items-center gap-5">
                            {p.imageUrl && (
                                <div className="gallery-frame w-14 shrink-0">
                                    {/* eslint-disable-next-line @next/next/no-img-element */}
                                    <img src={p.imageUrl} alt="" className="aspect-4/5 size-full object-cover" />
                                </div>
                            )}
                            <div className="min-w-0 flex-1">
                                <p className="font-heading text-base text-foreground">{p.name}</p>
                                <p className="text-sm text-muted-foreground">Closest match {p.highestMatchPercent}%</p>
                            </div>
                            <Button variant="outline" size="sm" onClick={() => showMatches(p.id)}>
                                View matches
                            </Button>
                            <Button size="sm" onClick={() => clear(p.id)}>
                                Clear (false positive)
                            </Button>
                        </div>
                        {matches[p.id] && (
                            <ul className="mt-3 space-y-2 pl-4 text-sm">
                                {matches[p.id].map((m, i) => (
                                    <li key={i} className="flex items-center gap-3">
                                        <Badge variant="destructive">{m.matchPercent}%</Badge>
                                        {m.sourcePageUrl ? (
                                            <a
                                                href={m.sourcePageUrl}
                                                target="_blank"
                                                rel="noopener noreferrer"
                                                className="text-primary underline underline-offset-4"
                                            >
                                                {m.title ?? m.domain ?? m.sourcePageUrl}
                                            </a>
                                        ) : (
                                            <span>{m.title ?? m.domain}</span>
                                        )}
                                    </li>
                                ))}
                            </ul>
                        )}
                    </li>
                ))}
                {flagged.length === 0 && <li className="py-4 text-sm text-muted-foreground">Nothing flagged.</li>}
            </ul>

            <h2 className="mt-12 font-heading text-xl text-foreground">Audit runs</h2>
            <table className="mt-4 w-full text-left text-sm">
                <thead className="text-muted-foreground">
                    <tr>
                        <th className="py-2">Started</th>
                        <th>Status</th>
                        <th>Checked</th>
                        <th>Flagged</th>
                        <th>Threshold</th>
                    </tr>
                </thead>
                <tbody className="divide-y divide-border">
                    {runs.map((r) => (
                        <tr key={r.id} title={r.error ?? undefined}>
                            <td className="py-2">{new Date(r.startedUtc).toLocaleString()}</td>
                            <td>{r.status}</td>
                            <td>{r.imagesChecked}</td>
                            <td>{r.imagesFlagged}</td>
                            <td>{r.thresholdPercent}%</td>
                        </tr>
                    ))}
                </tbody>
            </table>
        </>
    );
}
