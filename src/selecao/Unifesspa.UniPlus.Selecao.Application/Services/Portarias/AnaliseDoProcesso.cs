namespace Unifesspa.UniPlus.Selecao.Application.Services.Portarias;

using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;

/// <summary>Uma análise da versão publicada vigente, na fase ou na etapa em que é declarada.</summary>
internal sealed record AnaliseDoProcesso(Guid AnaliseId, Guid FaseId, Guid? EtapaId, string Nome, TipoDeBanca Tipo, IReadOnlyList<Guid> Bancas)
{
    /// <summary>A unidade que cuida das bancas da análise; nula quando a versão não diz.</summary>
    internal UnidadeDaFase? Unidade { get; init; }

    internal bool TemABanca(Guid bancaId) => Bancas.Contains(bancaId);

    internal string NomeSemCadastro(Guid bancaId) =>
        Bancas.Count == 1 ? Nome : $"{Nome} — banca {Bancas.TakeWhile(id => id != bancaId).Count() + 1}";

    /// <summary>Se a mesma unidade cuida das duas; análise sem unidade não é da mesma que outra.</summary>
    internal bool EhDaMesmaUnidadeQue(AnaliseDoProcesso outra) => Unidade is { } unidade && outra.Unidade?.UnidadeId == unidade.UnidadeId;
}

/// <summary>As análises do processo e quais delas a pessoa alcança com a permissão pedida.</summary>
internal sealed record AnalisesComAcesso(IReadOnlyList<AnaliseDoProcesso> Todas, IReadOnlySet<Guid> Permitidas)
{
    internal bool Existe(Guid analiseId) => Todas.Any(analise => analise.AnaliseId == analiseId);

    /// <summary>A primeira análise que quem pede alcança e a que a portaria se aplica; nula quando ela não alcança a portaria.</summary>
    internal AnaliseDoProcesso? PelaQualAlcanca(PortariaDeDesignacao portaria) =>
        Todas.FirstOrDefault(analise => Permitidas.Contains(analise.AnaliseId) && portaria.AplicaSeA(analise.AnaliseId));

    internal IReadOnlyList<AnaliseDoProcesso> Informadas(IEnumerable<Guid> ids)
    {
        HashSet<Guid> procuradas = [.. ids];
        return [.. Todas.Where(analise => procuradas.Contains(analise.AnaliseId))];
    }

    internal IReadOnlyList<AnaliseDoProcesso> AcrescentadasOuRetiradas(PortariaDeDesignacao portaria, IEnumerable<Guid> pedidas)
    {
        HashSet<Guid> mudadas = [.. portaria.Analises.Select(analise => analise.AnaliseId)];
        mudadas.SymmetricExceptWith(pedidas);
        return Informadas(mudadas);
    }
}
