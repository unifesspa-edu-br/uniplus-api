namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.Entities;

using AwesomeAssertions;

using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

public sealed class DefinicaoDosParametrosDaEntrevistaTests
{
    private static readonly Guid Processo = Guid.CreateVersion7();
    private static readonly Guid Banca = Guid.CreateVersion7();
    private static readonly DateTimeOffset Instante = new DateTimeOffset(2027, 1, 20, 9, 30, 0, TimeSpan.FromHours(-3)).AddTicks(7);
    private static readonly PessoaDaBanca Autora = new("emissor", "conta-da-unidade", "Fernanda Drumond");

    [Fact(DisplayName = "A primeira definição é a de número 1, com os parâmetros, a autoria e o instante em UTC na precisão do banco")]
    public void Registrar_Primeira_GuardaOsDados()
    {
        DefinicaoDosParametrosDaEntrevista definicao = Registrar(null, Parametros(20, 10, 5, 48));

        (definicao.ProcessoSeletivoId, definicao.BancaId, definicao.Numero).Should().Be((Processo, Banca, 1));
        (definicao.DuracaoEmMinutos, definicao.ToleranciaDeAtrasoDaPessoaCandidataEmMinutos, definicao.ToleranciaDeAtrasoDaBancaEmMinutos,
            definicao.AntecedenciaMinimaDeAvisoEmHoras).Should().Be((20, 10, 5, 48));
        (definicao.DefinidaPorEmissor, definicao.DefinidaPorContaId, definicao.DefinidaPorNome).Should().Be((Autora.Emissor, Autora.ContaId, Autora.Nome));
        definicao.Id.Should().NotBeEmpty();
        definicao.DefinidaEm.Should().BeExactly(new DateTimeOffset(2027, 1, 20, 12, 30, 0, TimeSpan.Zero));
    }

    [Fact(DisplayName = "A definição seguinte recebe o número que sucede o da última")]
    public void Registrar_Seguinte_AvancaONumero() => Registrar(Registrar(null, Parametros(20)), Parametros(30)).Numero.Should().Be(2);

    [Theory(DisplayName = "Os parâmetros recuperam todos os valores registrados, inclusive a escolha de gravação")]
    [InlineData(null)]
    [InlineData(false)]
    [InlineData(true)]
    public void Parametros_DefinicaoRegistrada_DevolveOsValores(bool? escolha)
    {
        ParametrosDaEntrevista parametros = Parametros(20, 10, 5, 48, escolha);

        Registrar(null, parametros).Parametros.Should().Be(parametros);
    }

    [Theory(DisplayName = "Muda a definição a diferença em qualquer um dos parâmetros")]
    [InlineData(20, 10, 5, 48, false)]
    [InlineData(30, 10, 5, 48, true)]
    [InlineData(20, 15, 5, 48, true)]
    [InlineData(20, null, 5, 48, true)]
    [InlineData(20, 10, 15, 48, true)]
    [InlineData(20, 10, null, 48, true)]
    [InlineData(20, 10, 5, 24, true)]
    [InlineData(20, 10, 5, null, true)]
    public void MudaPara_ComparaCadaUm(int duracao, int? daPessoaCandidata, int? daBanca, int? antecedencia, bool muda) =>
        Registrar(null, Parametros(20, 10, 5, 48)).MudaPara(Parametros(duracao, daPessoaCandidata, daBanca, antecedencia)).Should().Be(muda);

    [Theory(DisplayName = "A escolha é guardada e sua alteração muda a definição")]
    [InlineData(null, false, true)]
    [InlineData(false, true, true)]
    [InlineData(false, null, true)]
    [InlineData(false, false, false)]
    [InlineData(null, null, false)]
    public void MudaPara_EscolhaDaGravacao_Compara(bool? anterior, bool? nova, bool muda)
    {
        DefinicaoDosParametrosDaEntrevista definicao = Registrar(null, Parametros(20, escolha: anterior));

        definicao.DiscussaoGravada.Should().Be(anterior);
        definicao.MudaPara(Parametros(20, escolha: nova)).Should().Be(muda);
    }

    [Fact(DisplayName = "Repetir os parâmetros, contrariar a última definição ou registrar sem identificar é erro de programação")]
    public void Registrar_Inconsistente_Lanca()
    {
        DefinicaoDosParametrosDaEntrevista ultima = Registrar(null, Parametros(20));
        DefinicaoDosParametrosDaEntrevista deOutra =
            DefinicaoDosParametrosDaEntrevista.Registrar(Processo, Guid.CreateVersion7(), null, Parametros(20), Autora, Instante);
        Action[] registros =
        [
            () => Registrar(ultima, Parametros(20)),
            () => Registrar(deOutra, Parametros(30)),
            () => DefinicaoDosParametrosDaEntrevista.Registrar(Guid.Empty, Banca, null, Parametros(20), Autora, Instante),
            () => DefinicaoDosParametrosDaEntrevista.Registrar(Processo, Guid.Empty, null, Parametros(20), Autora, Instante),
            () => DefinicaoDosParametrosDaEntrevista.Registrar(Processo, Banca, null, Parametros(20), Autora, default),
        ];

        registros.Should().AllSatisfy(static registro => registro.Should().Throw<ArgumentException>());
    }

    private static ParametrosDaEntrevista Parametros(
        int duracao, int? daPessoaCandidata = null, int? daBanca = null, int? antecedencia = null, bool? escolha = null) =>
        ParametrosDaEntrevista.Conferir(duracao, daPessoaCandidata, daBanca, antecedencia, escolha).Value!;

    private static DefinicaoDosParametrosDaEntrevista Registrar(DefinicaoDosParametrosDaEntrevista? ultima, ParametrosDaEntrevista parametros) =>
        DefinicaoDosParametrosDaEntrevista.Registrar(Processo, Banca, ultima, parametros, Autora, Instante);
}
