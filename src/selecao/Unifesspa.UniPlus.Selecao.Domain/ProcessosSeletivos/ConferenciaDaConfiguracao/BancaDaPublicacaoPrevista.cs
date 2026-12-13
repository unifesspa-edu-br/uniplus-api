namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.ConferenciaDaConfiguracao;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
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
        bool bancasRecusadas = configuracao.Origem.PartesRecusadas.Any(static parte =>
            parte.Caminho.Contains("bancas", StringComparison.OrdinalIgnoreCase)
            || parte.Caminho is "fases" or "etapas");
        return [.. fases.SelectMany((fase, i) => DaFase(fase, i, chaves, bancasRecusadas, configuracao.Origem.TemParteRecusadaEm($"fases[{i}].bancasRequeridas"))),
            .. etapas.SelectMany((etapa, i) => DaEtapa(etapa, i, chaves, bancasRecusadas, configuracao.Origem.TemParteRecusadaEm($"etapas[{i}].bancas")))];
    }

    private static IEnumerable<FieldError> DaFase(FaseCronograma fase, int indice, HashSet<string> chaves, bool incompletas, bool lugarIncompleto) =>
        OrdemDaConfiguracao.ProdutosDaFase(fase.Produtos).Select((produto, posicao) => (produto, posicao))
            .Select(par => Recusa(par.produto.BancaResponsavelChave, par.produto.Papel, fase.TiposDeDecisao,
                fase.BancasRequeridas.Select(static b => (b.Chave.Valor, b.Tipo)), chaves, (incompletas, lugarIncompleto), $"fases[{indice}].produtos[{par.posicao}].bancaResponsavelChave"))
            .OfType<FieldError>();

    private static IEnumerable<FieldError> DaEtapa(EtapaProcesso etapa, int indice, HashSet<string> chaves, bool incompletas, bool lugarIncompleto) =>
        OrdemDaConfiguracao.ProdutosDaEtapa(etapa.Produtos).Select((produto, posicao) => (produto, posicao))
            .Select(par => Recusa(par.produto.BancaResponsavelChave, par.produto.Papel, etapa.TiposDeDecisao,
                etapa.Bancas.Select(static b => (b.Chave.Valor, b.Tipo)), chaves, (incompletas, lugarIncompleto), $"etapas[{indice}].produtos[{par.posicao}].bancaResponsavelChave"))
            .OfType<FieldError>();

    private static FieldError? Recusa(string? chave, PapelDaPublicacaoPrevista? papel, IReadOnlyList<TipoMotivoDeDecisao> materias,
        IEnumerable<(string Chave, TipoDeBancaCopiado Tipo)> bancas, HashSet<string> chaves, (bool Incompletas, bool LugarIncompleto) leitura, string campo)
    {
        if (chave is null) return null;
        (string Chave, TipoDeBancaCopiado Tipo) banca = bancas.FirstOrDefault(b => string.Equals(b.Chave, chave, StringComparison.Ordinal));
        if (banca.Tipo is null)
        {
            if (leitura.LugarIncompleto || (leitura.Incompletas && !chaves.Contains(chave))) return null;
            return new FieldError(campo, chaves.Contains(chave)
                ? new DomainError(ForaDoContexto, Detalhe)
                : new DomainError(DocumentoDaConfiguracaoErrorCodes.ChaveInexistente, "A chave citada não é de nenhuma banca deste documento."));
        }

        return papel is not null && materias.Any(banca.Tipo.AvaliaODecisao)
            ? null : new FieldError(campo, new DomainError(ForaDoContexto, Detalhe));
    }
}
