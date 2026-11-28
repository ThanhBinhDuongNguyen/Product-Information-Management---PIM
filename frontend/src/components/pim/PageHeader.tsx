import type { ReactNode } from "react";

type PageHeaderProps = {
  eyebrow?: string;
  title: string;
  description?: string;
  meta?: ReactNode;
  actions?: ReactNode;
  back?: ReactNode;
  className?: string;
};

export function PageHeader({ eyebrow, title, description, meta, actions, back, className = "" }: PageHeaderProps) {
  return (
    <header className={`pim-page-header ${className}`}>
      <div className="pim-page-header__main">
        {back}
        {eyebrow && <p className="pim-page-header__eyebrow">{eyebrow}</p>}
        <h1>{title}</h1>
        {description && <p className="pim-page-header__description">{description}</p>}
        {meta && <div className="pim-page-header__meta">{meta}</div>}
      </div>
      {actions && <div className="pim-page-header__actions">{actions}</div>}
    </header>
  );
}
