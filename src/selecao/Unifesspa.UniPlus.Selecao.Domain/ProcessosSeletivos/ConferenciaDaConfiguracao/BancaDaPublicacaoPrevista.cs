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

    private static IEnumerable<FieldError> DaFase(FaseCronograma fase, int indice, HashSet<string> chaves, OrigemNoDocumento origem) =>
        OrdemDaConfiguracao.ProdutosDaFase(fase.Produtos).Select((produto, posicao) => (produto, posicao))
            .OrderBy(par => origem.TemPosicaoDeOrigem($"fases[{indice}].produtos", par.posicao) ? 0 : 1)
            .ThenBy(par => origem.TemPosicaoDeOrigem($"fases[{indice}].produtos", par.posicao) ? origem.PosicaoDeOrigem($"fases[{indice}].produtos", par.posicao) : par.posicao)
            .Select(par => Recusa(par.produto.BancaResponsavelChave, par.produto.Papel, fase.TiposDeDecisao,
                fase.BancasRequeridas.Select(static b => (b.Chave.Valor, b.Tipo)), chaves, origem, $"fases[{indice}].produtos[{par.posicao}].bancaResponsavelChave"))
            .OfType<FieldError>();

    private static IEnumerable<FieldError> DaEtapa(EtapaProcesso etapa, int indice, FaseCronograma[] fases, HashSet<string> chaves, OrigemNoDocumento origem) =>
        OrdemDaConfiguracao.ProdutosDaEtapa(etapa.Produtos).Select((produto, posicao) => (produto, posicao))
            .OrderBy(par => origem.TemPosicaoDeOrigem($"etapas[{indice}].produtos", par.posicao) ? 0 : 1)
            .ThenBy(par => origem.TemPosicaoDeOrigem($"etapas[{indice}].produtos", par.posicao) ? origem.PosicaoDeOrigem($"etapas[{indice}].produtos", par.posicao) : par.posicao)
            .Select(par => Recusa(par.produto.BancaResponsavelChave, par.produto.Papel, etapa.TiposDeDecisao,
                BancasAlcancadas(etapa, fases), chaves, origem, $"etapas[{indice}].produtos[{par.posicao}].bancaResponsavelChave"))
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

    private static FieldError? Recusa(string? chave, PapelDaPublicacaoPrevista? papel, IReadOnlyList<TipoMotivoDeDecisao> materias,
        IEnumerable<(string Chave, TipoDeBancaCopiado Tipo)> bancas, HashSet<string> chaves, OrigemNoDocumento origem, string campo)
    {
        if (chave is null) return null;
        (string Chave, TipoDeBancaCopiado Tipo) banca = bancas.FirstOrDefault(b => string.Equals(b.Chave, chave, StringComparison.Ordinal));
        if (banca.Tipo is null)
        {
            if (BancaIndeterminada(origem, chave)) return null;
            return new FieldError(campo, chaves.Contains(chave)
                ? new DomainError(ForaDoContexto, Detalhe)
                : new DomainError(DocumentoDaConfiguracaoErrorCodes.ChaveInexistente, "A chave citada não é de nenhuma banca deste documento."));
        }

        return papel is not null && materias.Any(banca.Tipo.AvaliaODecisao)
            ? null : new FieldError(campo, new DomainError(ForaDoContexto, Detalhe));
    }
}
