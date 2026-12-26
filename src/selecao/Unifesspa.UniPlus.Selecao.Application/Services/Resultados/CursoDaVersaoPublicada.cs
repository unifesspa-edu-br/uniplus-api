namespace Unifesspa.UniPlus.Selecao.Application.Services.Resultados;

using Unifesspa.UniPlus.Application.Abstractions.Respostas;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.DTOs;
using Unifesspa.UniPlus.Selecao.Application.DTOs.Resultados;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;

/// <summary>
/// Como a inscrição ficou num curso escolhido, com os nomes que a versão publicada dá à oferta de curso e, havendo vaga, à
/// modalidade.
/// </summary>
internal static class CursoDaVersaoPublicada
{
    public static ResultadoNoCursoDto Descrever(ConfiguracaoVigente versao, Guid atoId, ResultadoDaPessoaNoCurso noCurso)
    {
        ConferirASituacaoPublicavel(atoId, noCurso.Situacao);
        ConfiguracaoDistribuicaoVagas? oferta = versao.Configuracao.Vagas.DistribuicaoVagas
            .SingleOrDefault(distribuicao => distribuicao.OfertaCursoOrigemId == noCurso.OfertaCursoOrigemId);
        if (oferta?.OfertaCurso is not { } curso)
        {
            throw DadoAusenteNaVersao.Erro(versao.VersaoConfiguracaoId, "o curso escolhido");
        }

        return new(
            noCurso.NumeroDaOpcao,
            OfertaDeCursoCertameDto.DaCopia(oferta.OfertaCursoOrigemId, curso).Nome,
            CodigoComRotulo<SituacaoNoCurso>.De(noCurso.Situacao),
            noCurso.Situacao == SituacaoNoCurso.Classificada ? ModalidadeDaVaga(versao, oferta, atoId, noCurso) : null);
    }

    // Cálculo com empate em aberto ou não concluído não se publica: a situação num resultado publicado é defeito. A mensagem vai
    // ao log e não diz como a pessoa ficou.
    private static void ConferirASituacaoPublicavel(Guid atoId, SituacaoNoCurso situacao)
    {
        if (situacao is SituacaoNoCurso.EmDisputa or SituacaoNoCurso.ResultadoNaoDefinido)
        {
            throw new InvalidOperationException(
                $"O resultado da classificação ligado ao ato {atoId} traz uma situação que um resultado publicado não tem.");
        }
    }

    private static ModalidadeDoResultadoDto ModalidadeDaVaga(
        ConfiguracaoVigente versao, ConfiguracaoDistribuicaoVagas oferta, Guid atoId, ResultadoDaPessoaNoCurso noCurso)
    {
        string codigo = noCurso.ModalidadeDaVagaCodigo
            ?? throw new InvalidOperationException($"O resultado da classificação ligado ao ato {atoId} não traz a vaga que a situação exige.");
        ModalidadeSelecionada modalidade = oferta.Modalidades.SingleOrDefault(item => item.Codigo == codigo)
            ?? throw DadoAusenteNaVersao.Erro(versao.VersaoConfiguracaoId, "a modalidade da vaga");

        return new(modalidade.Codigo, modalidade.Nome);
    }
}
