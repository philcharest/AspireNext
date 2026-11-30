"use client";

import { useEffect, useState } from "react";
import Link from "next/link";
import { Badge } from "@/components/ui/badge";
import { Input } from "@/components/ui/input";
import type { AdminProduct } from "./types";

export default function AdminProductsPage() {
    const [products, setProducts] = useState<AdminProduct[] | null>(null);
    const [query, setQuery] = useState("");

    useEffect(() => {
        fetch("/api/admin/products")
            .then((res) => (res.ok ? res.json() : []))
            .then(setProducts);
    }, []);

    if (products === null) {
        return <p className="text-muted-foreground">Loading...</p>;
    }

    const q = query.trim().toLowerCase();
    const visible = q
        ? products.filter(
              (p) =>
                  p.name.toLowerCase().includes(q) ||
                  (p.categoryName ?? "").toLowerCase().includes(q) ||
                  p.tags.some((t) => t.includes(q)),
          )
        : products;

    return (
        <>
            <Input
                type="search"
                value={query}
                onChange={(e) => setQuery(e.target.value)}
                placeholder="Search by name, collection or tag"
                aria-label="Search products"
                className="max-w-sm"
            />
            <p className="mt-3 text-sm text-muted-foreground">
                {visible.length} of {products.length} products
            </p>

            <ul className="mt-6 divide-y divide-border">
                {visible.map((product) => (
                    <li key={product.id} className="flex items-center gap-5 py-4">
                        {product.imageUrl && (
                            <div className="gallery-frame w-14 shrink-0">
                                {/* eslint-disable-next-line @next/next/no-img-element */}
                                <img
                                    src={product.imageUrl}
                                    alt=""
                                    className="aspect-4/5 size-full object-cover"
                                />
                            </div>
                        )}
                        <div className="min-w-0 flex-1">
                            <p className="font-heading text-base text-foreground">{product.name}</p>
                            <div className="mt-1 flex flex-wrap items-center gap-1.5 text-sm text-muted-foreground">
                                <span>{product.categoryName}</span>
                                {product.wrapStyle === "MirrorWrap" && <Badge variant="default">mirror wrap</Badge>}
                                {product.originalityStatus === "Flagged" && (
                                    <Badge variant="destructive">
                                        flagged{product.highestMatchPercent != null ? ` ${product.highestMatchPercent}%` : ""}
                                    </Badge>
                                )}
                                {(product.originalityStatus === "Verified" || product.originalityStatus === "Cleared") &&
                                    product.lastVerifiedUtc && (
                                        <Badge variant="secondary">
                                            verified {new Date(product.lastVerifiedUtc).toLocaleDateString()}
                                        </Badge>
                                    )}
                                {product.originalityStatus === "Unverified" && <Badge variant="outline">unverified</Badge>}
                                {product.tags.map((tag) => (
                                    <Badge key={tag} variant="outline">
                                        {tag}
                                    </Badge>
                                ))}
                            </div>
                        </div>
                        <Link
                            href={`/admin/products/${product.id}`}
                            className="text-sm text-primary underline underline-offset-4"
                        >
                            Edit
                        </Link>
                    </li>
                ))}
            </ul>
        </>
    );
}
