export type AdminProduct = {
    id: number;
    name: string;
    description: string | null;
    imageUrl: string | null;
    categoryId: number;
    categoryName: string | null;
    orientation: "Portrait" | "Landscape";
    wrapStyle: WrapStyle;
    tags: string[];
};

export type AdminCategory = {
    id: number;
    name: string;
};

export type WrapStyle = "ImageWrap" | "MirrorWrap";
