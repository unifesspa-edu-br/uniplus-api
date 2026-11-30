namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.Cronograma;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Cronograma;

using static Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.Cronograma.VersoesPublicadasDeTeste;

/// <summary>
/// A pergunta única "a fase pode começar?": com as condições que existem hoje, nada impede o início, e a resposta traz o
/// instante do primeiro dado.
/// </summary>
public sealed class CondicoesDoInicioDaFaseTests
{
    [Fact(DisplayName = "O primeiro dado de uma fase pode iniciá-la, no instante em que ele passou a contar")]
    public void PodeComecar_PrimeiroDado_RespondeSimComOInstanteDoDado()
    {
        DadoQuePodeIniciarAFase primeiroDado = new(Guid.CreateVersion7(), Versao(UmaFase()), Abertura);

        Result<DateTimeOffset> resposta = CondicoesDoInicioDaFase.PodeComecar(primeiroDado);

        resposta.IsSuccess.Should().BeTrue();
        resposta.Value.Should().Be(Abertura);
    }

    [Fact(DisplayName = "O dado que não se amarra a versão nenhuma também pode iniciar a fase")]
    public void PodeComecar_DadoSemVersaoAplicavel_RespondeSim()
    {
        DadoQuePodeIniciarAFase primeiroDado = new(Guid.CreateVersion7(), VersaoAplicavel: null, Abertura);

        CondicoesDoInicioDaFase.PodeComecar(primeiroDado).IsSuccess.Should().BeTrue();
    }

    [Fact(DisplayName = "Sem o dado a pergunta não se faz")]
    public void PodeComecar_DadoNulo_Lanca()
    {
        Func<Result<DateTimeOffset>> perguntar = () => CondicoesDoInicioDaFase.PodeComecar(null!);

        perguntar.Should().Throw<ArgumentNullException>();
    }
}
