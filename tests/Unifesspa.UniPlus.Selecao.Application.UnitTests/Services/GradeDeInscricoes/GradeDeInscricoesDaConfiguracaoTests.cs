namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.GradeDeInscricoes;

using AwesomeAssertions;

using Unifesspa.UniPlus.Selecao.Application.Services.GradeDeInscricoes;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.TestSupport;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Vagas;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

public sealed class GradeDeInscricoesDaConfiguracaoTests
{
    [Fact]
    public void De_DuasOfertasComModalidades_ConservaDadosEOrdemDeclarada()
    {
        ConfiguracaoDistribuicaoVagas primeira = OfertasDeTeste.Distribuicao(Guid.NewGuid(), "IND", "AC");
        ConfiguracaoDistribuicaoVagas segunda = OfertasDeTeste.Distribuicao(Guid.NewGuid(), "AC", "IND");
        GradeDeInscricoesDoProcesso grade = GradeDeInscricoesDaConfiguracao.De(Vagas([primeira, segunda], 2));

        grade.NumeroDeOpcoesDeCurso.Should().Be(2);
        grade.Ofertas.Select(oferta => oferta.OfertaCursoOrigemId).Should().Equal(primeira.OfertaCursoOrigemId, segunda.OfertaCursoOrigemId);
        ConferirOferta(grade.Ofertas[0], primeira, primeira.TotalDeVagasDoEdital);
        ConferirOferta(grade.Ofertas[1], segunda, segunda.TotalDeVagasDoEdital);
        grade.Ofertas[0].Modalidades.Select(modalidade => modalidade.Codigo).Should().Equal("IND", "AC");
        grade.Ofertas[1].Modalidades.Select(modalidade => modalidade.Codigo).Should().Equal("AC", "IND");
        grade.Ofertas[0].Modalidades.Select(modalidade => modalidade.Vagas).Should().Equal(10, 10);
    }

    private static void ConferirOferta(OfertaDaGrade grade, ConfiguracaoDistribuicaoVagas origem, int total)
    {
        grade.Copia.Should().Be(origem.OfertaCurso);
        grade.TotalDeVagas.Should().Be(total);
        grade.Modalidades.Select(modalidade => (modalidade.Codigo, modalidade.Nome, modalidade.Vagas))
            .Should().Equal(origem.Modalidades.Select(modalidade => (modalidade.Codigo, modalidade.Nome,
                origem.VagasOfertadas.Single(linha => linha.ModalidadeCodigo == modalidade.Codigo).Quantidade)));
    }

    [Fact]
    public void De_OpcoesDeCursoNaoDeclaradas_PreservaNulo()
    {
        GradeDeInscricoesDoProcesso grade = GradeDeInscricoesDaConfiguracao.De(Vagas([], null));

        grade.NumeroDeOpcoesDeCurso.Should().BeNull();
    }

    [Fact]
    public void De_OfertaSemCopia_LancaExcecao()
    {
        ConfiguracaoDistribuicaoVagas exemplo = OfertasDeTeste.Distribuicao(Guid.NewGuid(), "AC");
        ConfiguracaoDistribuicaoVagas oferta = ConfiguracaoDistribuicaoVagas.Criar(Guid.NewGuid(),
            new DistribuicaoDeVagasDeclarada
            {
                VagasOfertadasBase = exemplo.VagasOfertadasBase,
                PercentualDaReservaLegal = 1m,
                RegraDeDistribuicao = exemplo.RegraDistribuicao,
                Modalidades = [.. exemplo.Modalidades],
            }).Value!;

        Action converter = () => GradeDeInscricoesDaConfiguracao.De(Vagas([oferta], 1));

        converter.Should().Throw<InvalidOperationException>().WithMessage($"*{oferta.OfertaCursoOrigemId}*");
    }

    private static VagasDeclaradas Vagas(IReadOnlyList<ConfiguracaoDistribuicaoVagas> ofertas, int? numero) =>
        new(ofertas, new(numero, false), null, null, null, null, null);
}
