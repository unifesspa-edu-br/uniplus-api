namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.FasesEEtapas;

using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.ConceitoDaAvaliacao;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

internal static class ApoioDasCompetenciasDasBancas
{
    internal static ConfiguracaoDeclarada ConfiguracaoComCompetenciasConhecidas(
        IReadOnlyList<FaseCronograma> fases, IReadOnlyList<EtapaProcesso> etapas, ConfiguracaoDeclarada raiz)
    {
        ConferenciasDasBancasPorChave bancasDasFases = new(fases.SelectMany(static fase => fase.BancasRequeridas).Select(static banca => Filtro(banca.Chave, "AC")));
        ConferenciasDasBancasPorChave bancasDasEtapas = new(etapas.SelectMany(static etapa => etapa.Bancas).Select(static banca => Filtro(banca.Chave, "AC")));
        CronogramaDeclarado cronograma = new(raiz.Cronograma.Localidade, raiz.Cronograma.AlgoritmoContagemPrazo, fases, bancasDasFases);
        AvaliacaoDeclarada avaliacao = new(etapas, raiz.Avaliacao.CriteriosDesempate, raiz.Avaliacao.Classificacao, bancasDasEtapas);
        return new(raiz.Identidade, cronograma, avaliacao, raiz.Vagas, raiz.Exigencias, raiz.Coleta, raiz.DivulgacaoETaxa);
    }

    internal static ConferenciaDaBancaDeclarada Filtro(ChaveLocal chave, params string[]? codigos) => new(
        chave, codigos is null ? null : [.. codigos.Select(static codigo => ModalidadeDaConvocacaoCopiada.Criar(codigo, Guid.NewGuid()))], []);
}
