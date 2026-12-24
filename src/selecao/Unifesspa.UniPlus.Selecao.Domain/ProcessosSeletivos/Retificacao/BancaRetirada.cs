namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Retificacao;

using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.FasesEEtapas;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.LeituraDoDocumento;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>Uma banca ausente do documento enviado, identificada pela versão base.</summary>
public sealed record BancaRetirada(LugarDaBanca Lugar, string ChaveDoLugar, ChaveLocal Banca, Guid Id, string Ponteiro)
{
    /// <summary>Se é uma banca que a unidade cadastrou ao lado da que o documento retira; a chave é a da origem, a única que o edital tem.</summary>
    public bool CadastradaPelaUnidade { get; private init; }

    /// <summary>Identifica a banca nas mensagens de recusa.</summary>
    public string Citacao => CadastradaPelaUnidade
        ? $"banca que a unidade cadastrou ao lado da banca de nome-chave '{ValorCitadoNaRecusa.De(Banca.Valor)}'"
        : $"banca de nome-chave '{ValorCitadoNaRecusa.De(Banca.Valor)}'";

    /// <summary>As bancas que a unidade cadastrou ao lado das retiradas e que por isso saem com elas, no mesmo ponto do documento.</summary>
    public static IReadOnlyList<BancaRetirada> DasCadastradasAoLado(
        IReadOnlyList<BancaRetirada> retiradas, IReadOnlyCollection<IdentidadeDaBanca> bancasDoProcesso)
    {
        ArgumentNullException.ThrowIfNull(retiradas);
        ArgumentNullException.ThrowIfNull(bancasDoProcesso);
        return [.. retiradas.SelectMany(retirada => bancasDoProcesso
            .Where(banca => banca.BancaDeOrigemId == retirada.Id && !banca.EstaRetirada())
            .Select(banca => retirada with { Id = banca.Id, CadastradaPelaUnidade = true }))];
    }

    /// <summary>Encontra as bancas das fases e etapas retiradas.</summary>
    public static IReadOnlyList<BancaRetirada> DosLugaresRetirados(AlteracoesDoDocumento alteracoes, ConfiguracaoDeclarada configuracao)
    {
        ArgumentNullException.ThrowIfNull(alteracoes);
        ArgumentNullException.ThrowIfNull(configuracao);
        return [.. alteracoes.Itens.Where(AlteracoesAceitasNaRetificacao.ParteRetirada).SelectMany(alteracao =>
            alteracao.Bloco == AlteracoesDoDocumento.BlocoDasFases
                ? configuracao.Cronograma.CronogramaFases.Where(f => f.Chave.Valor == alteracao.Chave)
                    .SelectMany(f => f.BancasRequeridas.Select(b => new BancaRetirada(LugarDaBanca.Fase, f.Chave.Valor, b.Chave, b.Id, alteracao.Ponteiro)))
                : configuracao.Avaliacao.Etapas.Where(e => e.Chave.Valor == alteracao.Chave)
                    .SelectMany(e => e.Bancas.Select(b => new BancaRetirada(LugarDaBanca.Etapa, e.Chave.Valor, b.Chave, b.Id, alteracao.Ponteiro))))];
    }

    /// <summary>Encontra as bancas retiradas das fases e etapas que permanecem no documento.</summary>
    public static IReadOnlyList<BancaRetirada> Das(DeclaracoesDoDocumento documento, IReadOnlyList<FaseCronograma> fases, IReadOnlyList<EtapaProcesso> etapas, AlteracoesDoDocumento alteracoes)
    {
        ArgumentNullException.ThrowIfNull(documento);
        ArgumentNullException.ThrowIfNull(fases);
        ArgumentNullException.ThrowIfNull(etapas);
        ArgumentNullException.ThrowIfNull(alteracoes);
        return [.. alteracoes.Itens.Where(Corresponde).DistinctBy(static alteracao => (alteracao.Bloco, alteracao.Chave))
            .SelectMany(alteracao => alteracao.Bloco == AlteracoesDoDocumento.BlocoDasEtapas
                ? DasEtapas(documento, etapas, alteracao) : DasFases(documento, fases, alteracao))];
    }

    /// <summary>Reconhece a retirada de uma banca, sem confundi-la com a retirada do lugar que a contém.</summary>
    public static bool Corresponde(AlteracoesDoDocumento.Alteracao alteracao)
    {
        ArgumentNullException.ThrowIfNull(alteracao);
        return !string.IsNullOrEmpty(alteracao.Chave)
            && AlteracoesDoDocumento.BancaNaListaDoLugar(alteracao, TipoDaAlteracao.ParteRetirada);
    }

    private static IEnumerable<BancaRetirada> DasFases(DeclaracoesDoDocumento documento, IReadOnlyList<FaseCronograma> fases, AlteracoesDoDocumento.Alteracao alteracao)
    {
        FaseNoDocumento? enviada = documento.Fases.FirstOrDefault(fase => fase.Chave == alteracao.Chave);
        FaseCronograma? publicada = fases.FirstOrDefault(fase => fase.Chave.Valor == alteracao.Chave);
        return Retiradas(enviada?.Bancas, publicada?.BancasRequeridas.Select(static banca => (banca.Chave, banca.Id)), alteracao, LugarDaBanca.Fase);
    }

    private static IEnumerable<BancaRetirada> DasEtapas(DeclaracoesDoDocumento documento, IReadOnlyList<EtapaProcesso> etapas, AlteracoesDoDocumento.Alteracao alteracao)
    {
        EtapaNoDocumento? enviada = documento.Etapas.FirstOrDefault(etapa => etapa.Chave == alteracao.Chave);
        EtapaProcesso? publicada = etapas.FirstOrDefault(etapa => etapa.Chave.Valor == alteracao.Chave);
        return Retiradas(enviada?.Bancas, publicada?.Bancas.Select(static banca => (banca.Chave, banca.Id)), alteracao, LugarDaBanca.Etapa);
    }

    private static IEnumerable<BancaRetirada> Retiradas(IReadOnlyList<BancaNoDocumento>? enviadas,
        IEnumerable<(ChaveLocal Chave, Guid Id)>? publicadas, AlteracoesDoDocumento.Alteracao alteracao, LugarDaBanca lugar)
    {
        if (enviadas is null || publicadas is null) return [];
        HashSet<string> chaves = enviadas.Select(static banca => banca.Chave).ToHashSet(StringComparer.Ordinal);
        return publicadas.Where(banca => !chaves.Contains(banca.Chave.Valor))
            .Select(banca => new BancaRetirada(lugar, alteracao.Chave!, banca.Chave, banca.Id, alteracao.Ponteiro));
    }
}
