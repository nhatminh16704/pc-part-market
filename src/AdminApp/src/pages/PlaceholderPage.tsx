import React from 'react';

export const PlaceholderPage: React.FC<{ title: string; description: string }> = ({
  title,
  description,
}) => {
  return (
    <div className="bg-white border border-slate-200 rounded-2xl p-8">
      <h1 className="text-xl font-extrabold text-slate-900">{title}</h1>
      <p className="text-sm text-slate-500 mt-1">{description}</p>
    </div>
  );
};

