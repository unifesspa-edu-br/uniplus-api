namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.PessoasDoCalculo;

using AwesomeAssertions;

using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.Services.PessoasDoCalculo;
using Unifesspa.UniPlus.Selecao.Domain.Enums;

public sealed class SituacaoDaPessoaNoCursoTests
{
    private static readonly PessoaDoCurso Pessoa = new()
    {
        InscricaoId = Guid.CreateVersion7(),
        NumeroInscricao = null,
        NumeroDaOpcao = 1,
        Posicao = null,
        Modalidades = [],
        Eliminada = false,
        EmDisputaPelaUltimaVaga = false,
        Vaga = null,
        TemVagaEmOutroCurso = false,
    };

    [Theory]
    [InlineData(true, false, false, false, false, true, SituacaoNoCurso.Eliminada)]
    [InlineData(false, true, false, false, false, true, SituacaoNoCurso.Classificada)]
    [InlineData(false, false, true, false, false, false, SituacaoNoCurso.EmDisputa)]
    [InlineData(false, false, false, true, false, true, SituacaoNoCurso.ListaDeEspera)]
    [InlineData(false, false, false, false, true, true, SituacaoNoCurso.ClassificadaEmOutroCurso)]
    [InlineData(false, false, false, false, false, false, SituacaoNoCurso.ResultadoNaoDefinido)]
    [InlineData(false, false, false, false, false, true, SituacaoNoCurso.NaoClassificada)]
    public void SituacaoDe_ConclusaoDoCurso_DevolveSituacao(
        bool eliminada, bool vaga, bool disputa, bool espera, bool outroCurso, bool concluido, SituacaoNoCurso esperada)
    {
        PessoaDoCurso pessoa = Pessoa with
        {
            Eliminada = eliminada,
            EmDisputaPelaUltimaVaga = disputa,
            Vaga = vaga ? new("AC", "AC") : null,
            TemVagaEmOutroCurso = outroCurso,
            Colocacoes = espera ? [new("AC", 1)] : [],
        };
        ListaDasPessoasDoCurso.SituacaoDe(pessoa, concluido).Should().Be(esperada);
    }
}
