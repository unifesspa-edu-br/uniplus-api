namespace Unifesspa.UniPlus.Selecao.Application.Services;

using Domain.Entities;
using Domain.ProcessosSeletivos.Formularios;
using Domain.ProcessosSeletivos.Recursos;
using Domain.Services;
using Domain.ValueObjects;

/// <summary>
/// A configuração que a avaliação da inscrição lê, montada da mesma definição avaliável do formulário
/// que se publica: a viva do rascunho, para a pré-visualização, e a congelada da versão, para o
/// candidato (UNI-REQ-0084).
/// </summary>
/// <remarks>
/// Cada oferta de curso tem a distribuição de vagas dela, com as modalidades e as regras dela. A
/// configuração congelada da inscrição vale para as ofertas que o candidato escolheu — a 1ª e a 2ª
/// opção, quando a versão admite duas: as modalidades ofertadas e as derivações saem só da união das
/// distribuições dessas ofertas. Sem oferta escolhida, valem todas as distribuições — o candidato
/// ainda não escolheu, a tela mostra o que pode vir a valer e o envio exige a oferta. A configuração
/// viva, da pré-visualização, não tem candidato nem oferta e também vale pela união.
/// </remarks>
public static class ConfiguracaoAvaliavelDoProcesso
{
    /// <summary>A pré-visualização simula o processo inteiro: avalia todos os formulários, os de recurso inclusive.</summary>
    public static ConfiguracaoAvaliavel DaConfiguracaoViva(ProcessoSeletivo processo, DefinicaoAvaliavel avaliavel)
    {
        ArgumentNullException.ThrowIfNull(processo);
        ArgumentNullException.ThrowIfNull(avaliavel);

        return new ConfiguracaoAvaliavel(
            avaliavel.Definicao, avaliavel.Ofertas,
            RegrasDeComprovacaoDaVersao.DaConfiguracaoViva(processo),
            processo.DadosColetados, processo.GruposColetados,
            [.. processo.DistribuicaoVagas.SelectMany(static d => d.Modalidades)],
            processo.CronogramaFases, processo.Formularios)
        {
            FormulariosAvaliados = FormulariosDaInscricao.Selecionar(processo.Formularios, processo.CronogramaFases),
            // A pré-visualização mostra os documentos de todos os formulários: nenhum é separado como de recurso.
            FormulariosDeRecurso = new HashSet<CodigoDoFormulario>(),
        };
    }

    /// <param name="configuracao">A configuração publicada da versão.</param>
    /// <param name="avaliavel">A definição avaliável, montada para as mesmas <paramref name="ofertasDeCurso"/>.</param>
    /// <param name="ofertasDeCurso">As ofertas de curso escolhidas; vazia, ou ausente, quando ainda não há escolha.</param>
    public static ConfiguracaoAvaliavel DoCongelado(
        ConfiguracaoPublicada configuracao, DefinicaoAvaliavel avaliavel, IReadOnlyCollection<Guid>? ofertasDeCurso = null)
    {
        ArgumentNullException.ThrowIfNull(configuracao);
        ArgumentNullException.ThrowIfNull(avaliavel);

        return new ConfiguracaoAvaliavel(
            avaliavel.Definicao, avaliavel.Ofertas,
            RegrasDeComprovacaoDaVersao.DaConfiguracaoPublicada([.. configuracao.Exigencias.RegrasDeComprovacao.Where(static regra => regra.RegraQueContemId is null)]),
            [.. configuracao.Coleta.Itens], configuracao.Coleta.GruposColetados,
            [.. DerivacoesDaOferta.DistribuicaoDasOfertas(configuracao.Vagas.DistribuicaoVagas, ofertasDeCurso ?? []).SelectMany(static d => d.Modalidades)],
            configuracao.Cronograma.CronogramaFases,
            configuracao.Coleta.Formularios)
        {
            FormulariosAvaliados = FormulariosDaInscricao.Selecionar(configuracao.Coleta.Formularios, configuracao.Cronograma.CronogramaFases),
            FormulariosDeRecurso = FormulariosDosRecursos.Codigos(configuracao.Cronograma.CronogramaFases, configuracao.Avaliacao.Etapas),
        };
    }
}
