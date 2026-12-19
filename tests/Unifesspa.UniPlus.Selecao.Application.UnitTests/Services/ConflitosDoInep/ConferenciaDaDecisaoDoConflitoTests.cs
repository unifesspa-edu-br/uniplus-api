namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.ConflitosDoInep;

using AwesomeAssertions;

using Unifesspa.UniPlus.Selecao.Application.Services.ConflitosDoInep;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;

public sealed class ConferenciaDaDecisaoDoConflitoTests
{
    private static readonly Guid Curso = Guid.NewGuid();
    private static readonly Guid OutroCurso = Guid.NewGuid();

    [Fact]
    public void Conferir_OcorrenciaAusente_CortaDemaisRecusas() =>
        Codigos(conflito: null, 2, repetida: true).Should().Equal(NotasDoEnemErrorCodes.ConflitoNaoEncontrado);

    [Fact]
    public void Conferir_CursoNaoAtual_Recusa() =>
        Codigos(Conflito() with { CursosAtuais = [OutroCurso] }, 1, repetida: false).Should().Equal(NotasDoEnemErrorCodes.ConflitoNaoEncontrado);

    [Fact]
    public void Conferir_CursoSemAvaliacao_Recusa() =>
        Codigos(Conflito() with { Linhas = [] }, 1, repetida: false).Should().Equal(NotasDoEnemErrorCodes.ConflitoNaoEncontrado);

    [Fact]
    public void Conferir_ImportacaoNaoVigente_Recusa() =>
        Codigos(Conflito() with { Vigente = false }, 1, repetida: false).Should().Equal(NotasDoEnemErrorCodes.ConflitoDeImportacaoQueNaoVale);

    [Fact]
    public void Conferir_LinhaForaDaOcorrencia_CortaRepeticao() =>
        Codigos(Conflito(), 2, repetida: true).Should().Equal(NotasDoEnemErrorCodes.LinhaForaDoConflito);

    [Fact]
    public void Conferir_LinhaSemAvaliacaoNoCurso_CortaRepeticao()
    {
        ConflitoDoRetornoDoInep conflito = Conflito();
        var outraLinha = new LinhaDoConflito(Guid.NewGuid(), 2, "fictício", [], []);
        Codigos(conflito with { Linhas = [.. conflito.Linhas, outraLinha] }, 2, repetida: true).Should().Equal(NotasDoEnemErrorCodes.LinhaForaDoConflito);
    }

    [Fact]
    public void Conferir_EscolhaRepetida_Recusa() =>
        Codigos(Conflito(), 1, repetida: true).Should().Equal(NotasDoEnemErrorCodes.EscolhaRepetida);

    [Fact]
    public void Conferir_RecusasIndependentes_AcumulaNaOrdem() =>
        Codigos(Conflito() with { Vigente = false }, 1, repetida: true).Should().Equal(
            NotasDoEnemErrorCodes.ConflitoDeImportacaoQueNaoVale, NotasDoEnemErrorCodes.EscolhaRepetida);

    [Fact]
    public void Conferir_EscolhaValida_NaoRecusa() => Codigos(Conflito(), 1, repetida: false).Should().BeEmpty();

    private static string[] Codigos(ConflitoDoRetornoDoInep? conflito, int linha, bool repetida) =>
        [.. ConferenciaDaDecisaoDoConflito.Conferir(conflito, Curso, linha, repetida).Select(recusa => recusa.Error.Code)];

    private static ConflitoDoRetornoDoInep Conflito()
    {
        var avaliacao = new AvaliacaoDaLinhaDoConflito(Curso, "grupo", 1, 1);
        var linha = new LinhaDoConflito(Guid.NewGuid(), 1, "fictício", [], [avaliacao]);
        return new(Guid.NewGuid(), Guid.NewGuid(), NumeroDeInscricao: null, Vigente: true, [Curso], [linha], []);
    }
}
