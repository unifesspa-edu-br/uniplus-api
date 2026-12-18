namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.Cronograma;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Cronograma;

using static Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.Cronograma.VersoesPublicadasDeTeste;

/// <summary>
/// A pergunta única "a fase pode começar?": a fase sem fase anterior exigida começa no instante do primeiro dado; a que
/// tem anterior exigida só começa com todas concluídas no instante da avaliação, no maior entre o instante do dado e o da
/// conclusão das anteriores.
/// </summary>
public sealed class CondicoesDoInicioDaFaseTests
{
    private static readonly IReadOnlyDictionary<Guid, DateTimeOffset> SemConclusoes = new Dictionary<Guid, DateTimeOffset>();

    private static DadoQuePodeIniciarAFase DadoNoInstante(DateTimeOffset instante) => new(Guid.CreateVersion7(), Versao(UmaFase()), instante);

    [Fact(DisplayName = "O primeiro dado de uma fase sem anterior exigida pode iniciá-la, no instante em que ele passou a contar")]
    public void PodeComecar_SemAnteriorExigida_RespondeSimComOInstanteDoDado()
    {
        DadoQuePodeIniciarAFase primeiroDado = new(Guid.CreateVersion7(), Versao(UmaFase()), Abertura);

        Result<DateTimeOffset> resposta = CondicoesDoInicioDaFase.PodeComecar(primeiroDado, [], SemConclusoes, Abertura);

        resposta.IsSuccess.Should().BeTrue();
        resposta.Value.Should().Be(Abertura);
    }

    [Fact(DisplayName = "O dado que não se amarra a versão nenhuma também pode iniciar a fase sem anterior exigida")]
    public void PodeComecar_DadoSemVersaoAplicavel_RespondeSim()
    {
        DadoQuePodeIniciarAFase primeiroDado = new(Guid.CreateVersion7(), VersaoAplicavel: null, Abertura);

        CondicoesDoInicioDaFase.PodeComecar(primeiroDado, [], SemConclusoes, Abertura).IsSuccess.Should().BeTrue();
    }

    [Fact(DisplayName = "Sem o dado a pergunta não se faz")]
    public void PodeComecar_DadoNulo_Lanca()
    {
        Func<Result<DateTimeOffset>> perguntar = () => CondicoesDoInicioDaFase.PodeComecar(null!, [], SemConclusoes, Abertura);

        perguntar.Should().Throw<ArgumentNullException>();
    }

    [Fact(DisplayName = "A fase anterior exigida que não consta das conclusões não está concluída, e a fase não começa")]
    public void PodeComecar_AnteriorSemConclusao_Recusa()
    {
        Guid anterior = Guid.CreateVersion7();

        Result<DateTimeOffset> resposta = CondicoesDoInicioDaFase.PodeComecar(DadoNoInstante(Abertura), [anterior], SemConclusoes, Abertura.AddDays(30));

        resposta.IsFailure.Should().BeTrue();
        resposta.Error!.Code.Should().Be(CondicoesDoInicioDaFase.FaseAnteriorNaoConcluida);
    }

    [Fact(DisplayName = "A anterior concluída antes do dado deixa a fase começar no instante do dado")]
    public void PodeComecar_AnteriorConcluidaAntesDoDado_ComecaNoInstanteDoDado()
    {
        Guid anterior = Guid.CreateVersion7();
        Dictionary<Guid, DateTimeOffset> conclusoes = new() { [anterior] = Abertura.AddDays(-2) };

        Result<DateTimeOffset> resposta = CondicoesDoInicioDaFase.PodeComecar(DadoNoInstante(Abertura), [anterior], conclusoes, Abertura);

        resposta.Value.Should().Be(Abertura);
    }

    [Fact(DisplayName = "A anterior concluída depois do dado, mas até o instante da avaliação, adia o início da fase para a conclusão")]
    public void PodeComecar_AnteriorConcluidaDepoisDoDado_ComecaNaConclusao()
    {
        Guid anterior = Guid.CreateVersion7();
        Dictionary<Guid, DateTimeOffset> conclusoes = new() { [anterior] = Abertura.AddDays(3) };

        Result<DateTimeOffset> resposta = CondicoesDoInicioDaFase.PodeComecar(DadoNoInstante(Abertura), [anterior], conclusoes, Abertura.AddDays(5));

        resposta.Value.Should().Be(Abertura.AddDays(3));
    }

    [Fact(DisplayName = "A anterior que só conclui depois do instante da avaliação ainda não estava concluída nele")]
    public void PodeComecar_AnteriorConcluidaDepoisDaAvaliacao_Recusa()
    {
        Guid anterior = Guid.CreateVersion7();
        Dictionary<Guid, DateTimeOffset> conclusoes = new() { [anterior] = Abertura.AddDays(3) };

        CondicoesDoInicioDaFase.PodeComecar(DadoNoInstante(Abertura), [anterior], conclusoes, Abertura.AddDays(2)).IsFailure.Should().BeTrue();
        CondicoesDoInicioDaFase.PodeComecar(DadoNoInstante(Abertura), [anterior], conclusoes, Abertura.AddDays(3)).IsSuccess.Should().BeTrue();
    }

    [Fact(DisplayName = "Com várias anteriores exigidas a fase espera todas e começa na última a concluir")]
    public void PodeComecar_VariasAnteriores_EsperaTodas()
    {
        Guid primeira = Guid.CreateVersion7();
        Guid segunda = Guid.CreateVersion7();
        Dictionary<Guid, DateTimeOffset> soUma = new() { [primeira] = Abertura.AddDays(1) };
        Dictionary<Guid, DateTimeOffset> ambas = new() { [primeira] = Abertura.AddDays(1), [segunda] = Abertura.AddDays(2) };

        CondicoesDoInicioDaFase.PodeComecar(DadoNoInstante(Abertura), [primeira, segunda], soUma, Abertura.AddDays(9)).IsFailure.Should().BeTrue();
        CondicoesDoInicioDaFase.PodeComecar(DadoNoInstante(Abertura), [primeira, segunda], ambas, Abertura.AddDays(9)).Value.Should().Be(Abertura.AddDays(2));
    }
}
