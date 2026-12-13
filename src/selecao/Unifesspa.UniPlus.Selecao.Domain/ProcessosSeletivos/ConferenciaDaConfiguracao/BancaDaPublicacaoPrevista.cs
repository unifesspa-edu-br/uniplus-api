namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.ConferenciaDaConfiguracao;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.FasesEEtapas;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Ordenacao;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>Confere a banca indicada em cada publicação prevista.</summary>
internal static class BancaDaPublicacaoPrevista
{
    internal const string ForaDoContexto = "publicacao_prevista.banca_fora_do_contexto";
    private const string Detalhe = "Indique uma banca responsável pela matéria e alcançada pelo item previsto.";

    internal static IReadOnlyList<FieldError> Conferir(ConfiguracaoDeclarada configuracao)
    {
        FaseCronograma[] fases = [.. configuracao.Cronograma.CronogramaFases];
        EtapaProcesso[] etapas = [.. configuracao.Avaliacao.Etapas];
        HashSet<string> chaves = [.. fases.SelectMany(static f => f.BancasRequeridas).Select(static b => b.Chave.Valor),
            .. etapas.SelectMany(static e => e.Bancas).Select(static b => b.Chave.Valor)];
        return [.. configuracao.Origem.NaOrdemDeOrigem("fases", fases.Length).SelectMany(i => DaFase(fases[i], i, chaves, configuracao.Origem)),
            .. configuracao.Origem.NaOrdemDeOrigem("etapas", etapas.Length).SelectMany(i => DaEtapa(etapas[i], i, fases, chaves, configuracao.Origem))];
    }

    private static IEnumerable<FieldError> DaFase(FaseCronograma fase, int indice, HashSet<string> chaves, OrigemNoDocumento origem)
    {
        Alcance alcance = new(fase.TiposDeDecisao, [.. fase.BancasRequeridas.Select(static b => (b.Chave.Valor, b.Tipo))], chaves, origem);
        return OrdemDaConfiguracao.ProdutosDaFase(fase.Produtos).Select((produto, posicao) => (produto, posicao))
            .OrderBy(par => origem.TemPosicaoDeOrigem($"fases[{indice}].produtos", par.posicao) ? 0 : 1)
            .ThenBy(par => origem.TemPosicaoDeOrigem($"fases[{indice}].produtos", par.posicao) ? origem.PosicaoDeOrigem($"fases[{indice}].produtos", par.posicao) : par.posicao)
            .SelectMany(par => DoProduto(par.produto.BancaResponsavelChave, [.. par.produto.BancasQuePublicam.Select(static b => b.Chave.Valor)], par.produto.Papel, alcance, $"fases[{indice}].produtos[{par.posicao}]"));
    }

    private static IEnumerable<FieldError> DaEtapa(EtapaProcesso etapa, int indice, FaseCronograma[] fases, HashSet<string> chaves, OrigemNoDocumento origem)
    {
        Alcance alcance = new(etapa.TiposDeDecisao, [.. BancasAlcancadas(etapa, fases)], chaves, origem);
        return OrdemDaConfiguracao.ProdutosDaEtapa(etapa.Produtos).Select((produto, posicao) => (produto, posicao))
            .OrderBy(par => origem.TemPosicaoDeOrigem($"etapas[{indice}].produtos", par.posicao) ? 0 : 1)
            .ThenBy(par => origem.TemPosicaoDeOrigem($"etapas[{indice}].produtos", par.posicao) ? origem.PosicaoDeOrigem($"etapas[{indice}].produtos", par.posicao) : par.posicao)
            .SelectMany(par => DoProduto(par.produto.BancaResponsavelChave, [.. par.produto.BancasQuePublicam.Select(static b => b.Chave.Valor)], par.produto.Papel, alcance, $"etapas[{indice}].produtos[{par.posicao}]"));
    }

    /// <summary>A banca responsável e, depois, cada banca da lista na posição dela: todas pela mesma recusa.</summary>
    private static IEnumerable<FieldError> DoProduto(
        string? responsavel, string[] publicam, PapelDaPublicacaoPrevista? papel, Alcance alcance, string produto) =>
        new[] { Recusa(responsavel, papel, alcance, $"{produto}.bancaResponsavelChave") }
            .Concat(publicam.Select((chave, posicao) => Recusa(chave, papel, alcance, $"{produto}.bancasQuePublicamChaves[{posicao}]")))
            .OfType<FieldError>();

    private static IEnumerable<(string Chave, TipoDeBancaCopiado Tipo)> BancasAlcancadas(EtapaProcesso etapa, FaseCronograma[] fases)
    {
        IEnumerable<(string Chave, TipoDeBancaCopiado Tipo)> proprias = etapa.Bancas.Select(static banca => (banca.Chave.Valor, banca.Tipo));
        if (etapa.Bancas.Any(banca => etapa.TiposDeDecisao.Any(banca.Tipo.AvaliaODecisao))) return proprias;
        return proprias.Concat(fases.Where(fase => string.Equals(fase.Codigo, etapa.FaseCodigo, StringComparison.Ordinal))
            .SelectMany(static fase => fase.BancasRequeridas.Select(static banca => (banca.Chave.Valor, banca.Tipo))));
    }

    private static bool BancaIndeterminada(OrigemNoDocumento origem, string chave) =>
        origem.PartesRecusadas.Any(parte =>
            parte.Caminho is "fases" or "etapas"
            || ((parte.Caminho.EndsWith(".bancas", StringComparison.Ordinal)
                || parte.Caminho.EndsWith(".bancasRequeridas", StringComparison.Ordinal))
                && (parte.Chave is null || string.Equals(parte.Chave, chave, StringComparison.Ordinal))));

    private static FieldError? Recusa(string? chave, PapelDaPublicacaoPrevista? papel, Alcance alcance, string campo)
    {
        if (chave is null) return null;
        (string Chave, TipoDeBancaCopiado Tipo) banca = alcance.Bancas.FirstOrDefault(b => string.Equals(b.Chave, chave, StringComparison.Ordinal));
        if (banca.Tipo is null)
        {
            if (BancaIndeterminada(alcance.Origem, chave)) return null;
            return new FieldError(campo, alcance.Chaves.Contains(chave)
                ? new DomainError(ForaDoContexto, Detalhe)
                : new DomainError(DocumentoDaConfiguracaoErrorCodes.ChaveInexistente, $"O nome-chave '{ValorCitadoNaRecusa.De(chave)}' não foi encontrado entre as bancas declaradas. Escolha uma banca declarada ou corrija o nome-chave."));
        }

        return papel is not null && alcance.Materias.Any(banca.Tipo.AvaliaODecisao)
            ? null : new FieldError(campo, new DomainError(ForaDoContexto, Detalhe));
    }

    /// <summary>O que cada citação de banca é conferida contra: as matérias, as bancas que o item alcança, as do documento e a origem.</summary>
    private sealed record Alcance(
        IReadOnlyList<TipoMotivoDeDecisao> Materias,
        (string Chave, TipoDeBancaCopiado Tipo)[] Bancas,
        HashSet<string> Chaves,
        OrigemNoDocumento Origem);
}
