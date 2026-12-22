namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.ConsequenciasDoDescumprimento;

using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Cronograma;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Etapas;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>
/// A eliminação que só alcança quem disputa algumas modalidades, ou quem pediu o acréscimo, é escolha do edital e nunca
/// impede a publicação: o aviso pede que o administrador a confira.
/// </summary>
internal static class AvisosDaEliminacao
{
    /// <summary>No máximo um aviso por parte: o da modalidade, quando cabem os dois.</summary>
    internal static IReadOnlyList<AvisoConformidade> Da(ConfiguracaoDeclarada configuracao, DadosDeModalidade dados)
    {
        string? dadoDoAcrescimo = DadoDoAcrescimo(configuracao);
        return [.. Declaradas(configuracao, dados).Select(eliminacao => Aviso(configuracao, eliminacao, dadoDoAcrescimo)).OfType<AvisoConformidade>()];
    }

    private static EliminacaoDeclarada[] Declaradas(ConfiguracaoDeclarada configuracao, DadosDeModalidade dados)
    {
        CronogramaDoProcesso cronograma = CronogramaDoProcesso.Do(configuracao.Cronograma.CronogramaFases, configuracao.Origem);
        EtapasDoProcesso etapas = EtapasDoProcesso.Das(configuracao.Avaliacao.Etapas, configuracao.Origem);
        return
        [
            .. ConsequenciasDosFormularios.Eliminacoes(configuracao, dados, cronograma),
            .. ConsequenciasDasBancas.Eliminacoes(configuracao, dados, cronograma, etapas),
            .. DasExigencias(configuracao, dados),
            .. DosGrupos(configuracao, dados),
        ];
    }

    private static AvisoConformidade? Aviso(ConfiguracaoDeclarada configuracao, EliminacaoDeclarada eliminacao, string? dadoDoAcrescimo)
    {
        if (AlcancaSemAlcancarAAmpla(configuracao, eliminacao.Alcanca))
        {
            return new(CodigosDeAvisoDeConformidade.EliminacaoRestritaAModalidade, DimensaoConformidade.ExigenciasDocumentais,
                $"{eliminacao.Declaracao}, mas {eliminacao.Pedido} em algumas modalidades. Confira se o edital prevê a eliminação ou só a perda da vaga reservada.");
        }
        return dadoDoAcrescimo is not null && eliminacao.SoSeAplicaComDadoVerdadeiro?.Invoke(dadoDoAcrescimo) == true
            ? new(CodigosDeAvisoDeConformidade.EliminacaoRestritaAoAcrescimo, DimensaoConformidade.ExigenciasDocumentais,
                $"{eliminacao.Declaracao}, mas {eliminacao.Pedido} a quem solicitou o acréscimo. Confira se o edital prevê a eliminação ou só a perda do acréscimo.")
            : null;
    }

    private static IEnumerable<EliminacaoDeclarada> DasExigencias(ConfiguracaoDeclarada configuracao, DadosDeModalidade dados) =>
        configuracao.Origem.NaOrdemDeOrigem("documentosExigidos.exigencias", configuracao.Exigencias.DocumentosExigidos.Count)
            .Where(indice => !Recusada(configuracao, $"documentosExigidos.exigencias[{indice}]"))
            .Select(indice => configuracao.Exigencias.DocumentosExigidos[indice])
            .Where(static exigencia => exigencia.ConsequenciaDoDescumprimento == ConsequenciaDoDescumprimento.EliminaDoProcesso)
            .Select(exigencia => new EliminacaoDeclarada(
                $"A exigência {CitacaoDaExigencia.No(configuracao, exigencia)} elimina do processo",
                "só é pedida",
                modalidade => exigencia.PodeAlcancarModalidade(modalidade, dados))
            {
                SoSeAplicaComDadoVerdadeiro = exigencia.SoSeAplicaComDadoVerdadeiro,
            });

    private static IEnumerable<EliminacaoDeclarada> DosGrupos(ConfiguracaoDeclarada configuracao, DadosDeModalidade dados) =>
        CoerenciaDaConsequenciaDoDescumprimento.Grupos(configuracao)
            .Where(par => par.Grupo.ConsequenciaDoDescumprimento == ConsequenciaDoDescumprimento.EliminaDoProcesso && !Recusada(configuracao, par.Caminho))
            .Select(par => new EliminacaoDeclarada(
                $"O grupo dos documentos {CitacaoDaExigencia.DoGrupo(configuracao, par.Grupo)} elimina do processo",
                "só é pedido",
                modalidade => par.Grupo.PodeAlcancarModalidade(modalidade, dados))
            {
                SoSeAplicaComDadoVerdadeiro = par.Grupo.SoSeAplicaComDadoVerdadeiro,
            });

    // Quem disputa cota também disputa a ampla concorrência: o que não se pede nela pesa só sobre a modalidade.
    private static bool AlcancaSemAlcancarAAmpla(ConfiguracaoDeclarada configuracao, Func<string, bool> alcanca) =>
        !Recusada(configuracao, "distribuicaoVagas")
        && configuracao.Vagas.DistribuicaoVagas.Any(oferta =>
            oferta.Modalidades.Any(modalidade => alcanca(modalidade.Codigo))
            && oferta.Modalidades.Any(CoerenciaDaConsequenciaDoDescumprimento.EhAmpla)
            && !oferta.Modalidades.Any(modalidade => CoerenciaDaConsequenciaDoDescumprimento.EhAmpla(modalidade) && alcanca(modalidade.Codigo)));

    private static string? DadoDoAcrescimo(ConfiguracaoDeclarada configuracao) =>
        Recusada(configuracao, "fada") ? null : configuracao.Vagas.Fada?.DadoElegibilidadeCodigo;

    private static bool Recusada(ConfiguracaoDeclarada configuracao, string caminho) =>
        CoerenciaDaConsequenciaDoDescumprimento.Recusada(configuracao, caminho);
}
