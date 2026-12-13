namespace Unifesspa.UniPlus.Selecao.Domain.Entities;

using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

public sealed class IdentidadeDaBanca : IParteDoProcesso
{
    public Guid Id { get; private init; }

    public ChaveLocal Chave { get; private init; }

    public LugarDaBanca Lugar { get; private init; }

    public Guid ProcessoSeletivoId { get; private set; }

    private IdentidadeDaBanca() { }

    internal static IdentidadeDaBanca DeclaradaEm(BancaRequerida banca) =>
        new() { Id = banca.Id, Chave = banca.Chave, Lugar = LugarDaBanca.Fase };

    internal static IdentidadeDaBanca DeclaradaEm(BancaDaEtapa banca) =>
        new() { Id = banca.Id, Chave = banca.Chave, Lugar = LugarDaBanca.Etapa };

    void IParteDoProcesso.VincularProcesso(Guid processoSeletivoId) => ProcessoSeletivoId = processoSeletivoId;
}
