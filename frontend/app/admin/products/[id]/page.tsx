"use client";

import { useEffect, useState } from "react";
import { useParams } from "next/navigation";
import Link from "next/link";
import { X } from "lucide-react";
import { Badge } from "@/components/ui/badge";
import { Button } from "@/components/ui/button";
import { Input } from "@/components/ui/input";
import { Label } from "@/components/ui/label";
import { extractError } from "@/lib/api-error";
import { apiFetch } from "@/lib/csrf";
import type { AdminCategory, AdminProduct, WrapStyle } from "../types";

const WRAP_OPTIONS: { value: WrapStyle; label: string; hint: string }[] = [
    {
        value: "ImageWrap",
        label: "Image wrap",
        hint: "The artwork continues around the frame. Best for landscapes and patterns.",
    },
    {
        value: "MirrorWrap",
        label: "Mirror wrap",
        hint: "The whole artwork stays on the front; the sides mirror its edges. Best when a subject sits near the edge.",
    },
];

// Matches the Input component's look for the native <textarea>/<select> it doesn't cover.
const FIELD_CLASS =
    "w-full min-w-0 rounded-lg border border-input bg-transparent px-2.5 py-1.5 text-base outline-none " +
    "transition-colors focus-visible:border-ring focus-visible:ring-3 focus-visible:ring-ring/50 md:text-sm " +
    "dark:bg-input/30";

export default function AdminEditProductPage() {
    const { id } = useParams<{ id: string }>();
    const [product, setProduct] = useState<AdminProduct | null>(null);
    const [categories, setCategories] = useState<AdminCategory[]>([]);
    const [notFound, setNotFound] = useState(false);

    const [name, setName] = useState("");
    const [description, setDescription] = useState("");
    const [categoryId, setCategoryId] = useState(0);
    const [wrapStyle, setWrapStyle] = useState<WrapStyle>("ImageWrap");
    const [tags, setTags] = useState<string[]>([]);
    const [tagDraft, setTagDraft] = useState("");

    const [saving, setSaving] = useState(false);
    const [error, setError] = useState<string | null>(null);
    const [saved, setSaved] = useState(false);

    useEffect(() => {
        fetch("/api/admin/categories")
            .then((res) => (res.ok ? res.json() : []))
            .then(setCategories);

        fetch(`/api/admin/products/${id}`).then(async (res) => {
            if (!res.ok) {
                setNotFound(true);
                return;
            }
            const loaded: AdminProduct = await res.json();
            setProduct(loaded);
            setName(loaded.name);
            setDescription(loaded.description ?? "");
            setCategoryId(loaded.categoryId);
            setWrapStyle(loaded.wrapStyle);
            setTags(loaded.tags);
        });
    }, [id]);

    function addTags(raw: string) {
        const added = raw
            .split(",")
            .map((t) => t.trim().toLowerCase())
            .filter((t) => t.length > 0 && !tags.includes(t));
        if (added.length > 0) setTags([...tags, ...new Set(added)]);
        setTagDraft("");
        setSaved(false);
    }

    async function handleSave(e: React.FormEvent) {
        e.preventDefault();
        setSaving(true);
        setError(null);
        setSaved(false);

        // Include a tag still sitting in the input, so it isn't silently dropped on save.
        const pending = tagDraft.trim().toLowerCase();
        const allTags = pending && !tags.includes(pending) ? [...tags, pending] : tags;

        const res = await apiFetch(`/api/admin/products/${id}`, {
            method: "PUT",
            headers: { "Content-Type": "application/json" },
            body: JSON.stringify({ name, description, categoryId, wrapStyle, tags: allTags }),
        });

        if (res.ok) {
            const updated: AdminProduct = await res.json();
            setProduct(updated);
            setTags(updated.tags);
            setTagDraft("");
            setSaved(true);
        } else {
            setError(await extractError(res));
        }
        setSaving(false);
    }

    if (notFound) {
        return (
            <p className="text-muted-foreground">
                Product not found.{" "}
                <Link href="/admin/products" className="text-primary underline underline-offset-4">
                    Back to products
                </Link>
            </p>
        );
    }

    if (!product) {
        return <p className="text-muted-foreground">Loading...</p>;
    }

    return (
        <div className="grid grid-cols-1 gap-10 md:grid-cols-[12rem_1fr]">
            <div>
                <Link href="/admin/products" className="text-sm text-primary underline underline-offset-4">
                    ← All products
                </Link>
                {product.imageUrl && (
                    <div className="gallery-frame mt-4">
                        {/* eslint-disable-next-line @next/next/no-img-element */}
                        <img src={product.imageUrl} alt={product.name} className="aspect-4/5 size-full object-cover" />
                    </div>
                )}
                <p className="mt-3 text-xs text-muted-foreground">
                    {product.orientation} · image and orientation are tied to the print files and can&apos;t be
                    changed here.
                </p>
            </div>

            <form onSubmit={handleSave} className="space-y-6">
                <div className="space-y-2">
                    <Label htmlFor="name">Name</Label>
                    <Input
                        id="name"
                        value={name}
                        onChange={(e) => {
                            setName(e.target.value);
                            setSaved(false);
                        }}
                        maxLength={200}
                        required
                    />
                </div>

                <div className="space-y-2">
                    <Label htmlFor="description">Description</Label>
                    <textarea
                        id="description"
                        value={description}
                        onChange={(e) => {
                            setDescription(e.target.value);
                            setSaved(false);
                        }}
                        maxLength={2000}
                        rows={5}
                        className={FIELD_CLASS}
                    />
                </div>

                <div className="space-y-2">
                    <Label htmlFor="collection">Collection</Label>
                    <select
                        id="collection"
                        value={categoryId}
                        onChange={(e) => {
                            setCategoryId(Number(e.target.value));
                            setSaved(false);
                        }}
                        className={`${FIELD_CLASS} h-8`}
                    >
                        {categories.map((c) => (
                            <option key={c.id} value={c.id}>
                                {c.name}
                            </option>
                        ))}
                    </select>
                </div>

                <fieldset className="space-y-2">
                    <legend className="text-sm font-medium">Canvas edges</legend>
                    {WRAP_OPTIONS.map((option) => (
                        <label key={option.value} className="flex cursor-pointer items-start gap-2.5">
                            <input
                                type="radio"
                                name="wrapStyle"
                                value={option.value}
                                checked={wrapStyle === option.value}
                                onChange={() => {
                                    setWrapStyle(option.value);
                                    setSaved(false);
                                }}
                                className="mt-1"
                            />
                            <span>
                                <span className="text-sm text-foreground">{option.label}</span>
                                <span className="block text-xs text-muted-foreground">{option.hint}</span>
                            </span>
                        </label>
                    ))}
                </fieldset>

                <div className="space-y-2">
                    <Label htmlFor="tags">Tags</Label>
                    {tags.length > 0 && (
                        <div className="flex flex-wrap gap-1.5">
                            {tags.map((tag) => (
                                <Badge key={tag} variant="outline" className="gap-1 pr-1">
                                    {tag}
                                    <button
                                        type="button"
                                        onClick={() => {
                                            setTags(tags.filter((t) => t !== tag));
                                            setSaved(false);
                                        }}
                                        aria-label={`Remove tag ${tag}`}
                                        className="rounded-sm hover:bg-muted"
                                    >
                                        <X className="size-3" />
                                    </button>
                                </Badge>
                            ))}
                        </div>
                    )}
                    <Input
                        id="tags"
                        value={tagDraft}
                        onChange={(e) => {
                            if (e.target.value.includes(",")) addTags(e.target.value);
                            else setTagDraft(e.target.value);
                        }}
                        onKeyDown={(e) => {
                            if (e.key === "Enter") {
                                e.preventDefault();
                                addTags(tagDraft);
                            }
                        }}
                        placeholder="Type a tag and press Enter (or separate with commas)"
                        maxLength={40}
                    />
                </div>

                {error && <p className="text-sm text-destructive">{error}</p>}

                <div className="flex items-center gap-4">
                    <Button type="submit" disabled={saving || name.trim() === ""}>
                        {saving ? "Saving..." : "Save changes"}
                    </Button>
                    {saved && <span className="text-sm text-muted-foreground">Saved.</span>}
                    <Link
                        href={`/product/${product.id}`}
                        className="text-sm text-primary underline underline-offset-4"
                    >
                        View in shop
                    </Link>
                </div>
            </form>
        </div>
    );
}
