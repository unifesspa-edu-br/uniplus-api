namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.PessoasDoCalculo;

using AwesomeAssertions;

using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.Queries.ClassificacaoDasInscricoes;
using Unifesspa.UniPlus.Selecao.Application.Services.PessoasDoCalculo;
using Unifesspa.UniPlus.Selecao.Domain.Enums;

public sealed class ListaDasPessoasDoCursoTests
{
    // Na lista de espera da ampla concorrência, a 1ª opção vem antes da 2ª, que tem posição melhor no curso.
    private static readonly PessoaDoCurso SegundaOpcao = Pessoa("30", posicao: 1, colocacaoNaAmpla: 2);
    private static readonly PessoaDoCurso PrimeiraOpcao = Pessoa("20", posicao: 2, colocacaoNaAmpla: 1);
    private static readonly PessoaDoCurso EliminadaDepois = Pessoa("12", posicao: null);
    private static readonly PessoaDoCurso EliminadaAntes = Pessoa("11", posicao: null);

    [Fact(DisplayName = "A lista de espera de uma modalidade segue a colocação nela, e não a posição no curso")]
    public void EmOrdem_ListaDeEsperaDaModalidade_PelaColocacao() =>
        Ordenar(new(SituacaoNoCurso.ListaDeEspera, "AC", false)).Should().Equal(PrimeiraOpcao, SegundaOpcao, EliminadaAntes, EliminadaDepois);

    [Theory(DisplayName = "Nos demais filtros vale a posição no curso, e depois os eliminados pelo número da inscrição")]
    [InlineData(null, null)]
    [InlineData(SituacaoNoCurso.ListaDeEspera, null)]
    [InlineData(null, "AC")]
    public void EmOrdem_DemaisFiltros_PelaPosicao(SituacaoNoCurso? situacao, string? modalidade) =>
        Ordenar(new(situacao, modalidade, false)).Should().Equal(SegundaOpcao, PrimeiraOpcao, EliminadaAntes, EliminadaDepois);

    [Theory(DisplayName = "Quem não tem vaga nem espera por ela não foi classificado, ou ainda não tem resultado se o cálculo parou")]
    [InlineData(true, false, SituacaoNoCurso.NaoClassificada)]
    [InlineData(false, false, SituacaoNoCurso.ResultadoNaoDefinido)]
    [InlineData(true, true, SituacaoNoCurso.ClassificadaEmOutroCurso)]
    public void SituacaoDe_SemVagaNoCurso(bool calculoConcluido, bool vagaEmOutroCurso, SituacaoNoCurso esperada) =>
        ListaDasPessoasDoCurso.SituacaoDe(Pessoa("40", posicao: 3) with { TemVagaEmOutroCurso = vagaEmOutroCurso }, calculoConcluido).Should().Be(esperada);

    private static IReadOnlyList<PessoaDoCurso> Ordenar(FiltroDasPessoasDoCalculo filtro) =>
        ListaDasPessoasDoCurso.EmOrdem([EliminadaDepois, PrimeiraOpcao, EliminadaAntes, SegundaOpcao], filtro);

    private static PessoaDoCurso Pessoa(string numero, int? posicao, int? colocacaoNaAmpla = null) => new()
    {
        InscricaoId = Guid.CreateVersion7(),
        NumeroInscricao = numero,
        NumeroDaOpcao = 1,
        Posicao = posicao,
        Modalidades = ["AC"],
        Eliminada = posicao is null,
        EmDisputaPelaUltimaVaga = false,
        Vaga = null,
        TemVagaEmOutroCurso = false,
        Colocacoes = colocacaoNaAmpla is { } colocacao ? [new("AC", colocacao)] : [],
    };
}
