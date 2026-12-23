namespace Unifesspa.UniPlus.Selecao.Application.Services.Resultados;

using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.DTOs;
using Unifesspa.UniPlus.Selecao.Application.DTOs.Resultados;
using Unifesspa.UniPlus.Selecao.Domain.Entities;

/// <summary>A vaga atribuída à inscrição, com os nomes que a versão publicada dá à oferta de curso e à modalidade.</summary>
internal static class VagaDaVersaoPublicada
{
    public static VagaDoResultadoDto Descrever(ConfiguracaoVigente versao, VagaNaClassificacao vaga)
    {
        ConfiguracaoDistribuicaoVagas? oferta = versao.Configuracao.Vagas.DistribuicaoVagas
            .SingleOrDefault(distribuicao => distribuicao.OfertaCursoOrigemId == vaga.OfertaCursoOrigemId);
        if (oferta?.OfertaCurso is not { } curso)
        {
            throw DadoAusenteNaVersao.Erro(versao.VersaoConfiguracaoId, "o curso da vaga");
        }

        ModalidadeSelecionada modalidade = oferta.Modalidades.SingleOrDefault(item => item.Codigo == vaga.ModalidadeCodigo)
            ?? throw DadoAusenteNaVersao.Erro(versao.VersaoConfiguracaoId, "a modalidade da vaga");

        string nomeDaOferta = OfertaDeCursoCertameDto.DaCopia(oferta.OfertaCursoOrigemId, curso).Nome;

        return new(nomeDaOferta, new(modalidade.Codigo, modalidade.Nome));
    }
}
