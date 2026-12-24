namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.Entities;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

public sealed class DefinicaoDaDuracaoDaEntrevistaTests
{
    private static readonly Guid Processo = Guid.CreateVersion7();
    private static readonly Guid Banca = Guid.CreateVersion7();
    private static readonly DateTimeOffset Instante = new DateTimeOffset(2027, 1, 20, 9, 30, 0, TimeSpan.FromHours(-3)).AddTicks(7);
    private static readonly PessoaDaBanca Autora = new("emissor", "conta-da-unidade", "Fernanda Drumond");

    [Fact(DisplayName = "A primeira definição é a de número 1, com a autoria e o instante em UTC na precisão do banco")]
    public void Registrar_Primeira_GuardaOsDados()
    {
        DefinicaoDaDuracaoDaEntrevista definicao = Registrar(null, 20);

        (definicao.ProcessoSeletivoId, definicao.BancaId, definicao.Numero, definicao.Minutos).Should().Be((Processo, Banca, 1, 20));
        (definicao.DefinidaPorEmissor, definicao.DefinidaPorContaId, definicao.DefinidaPorNome).Should().Be((Autora.Emissor, Autora.ContaId, Autora.Nome));
        definicao.Id.Should().NotBeEmpty();
        definicao.DefinidaEm.Should().BeExactly(new DateTimeOffset(2027, 1, 20, 12, 30, 0, TimeSpan.Zero));
    }

    [Fact(DisplayName = "A definição seguinte recebe o número que sucede o da última")]
    public void Registrar_Seguinte_AvancaONumero() => Registrar(Registrar(null, 20), 30).Numero.Should().Be(2);

    [Theory(DisplayName = "A duração informada é obrigatória e começa em um minuto")]
    [InlineData(null, false)]
    [InlineData(-1, false)]
    [InlineData(0, false)]
    [InlineData(1, true)]
    public void ConferirMinutos_ExigeUmMinuto(int? informados, bool aceita)
    {
        Result<int> conferidos = DefinicaoDaDuracaoDaEntrevista.ConferirMinutos(informados);

        conferidos.IsSuccess.Should().Be(aceita);
        conferidos.Errors.Select(static erro => (erro.Field, erro.Error.Code)).Should()
            .Equal(aceita ? [] : [("duracaoEmMinutos", CadastroDaBancaErrorCodes.DuracaoDaEntrevistaInvalida)]);
    }

    [Fact(DisplayName = "Repetir a duração, contrariar a última definição ou registrar sem conferir é erro de programação")]
    public void Registrar_Inconsistente_Lanca()
    {
        DefinicaoDaDuracaoDaEntrevista ultima = Registrar(null, 20);
        DefinicaoDaDuracaoDaEntrevista deOutra = DefinicaoDaDuracaoDaEntrevista.Registrar(Processo, Guid.CreateVersion7(), null, 20, Autora, Instante);
        Action[] registros =
        [
            () => Registrar(ultima, 20),
            () => Registrar(deOutra, 30),
            () => Registrar(null, 0),
            () => DefinicaoDaDuracaoDaEntrevista.Registrar(Guid.Empty, Banca, null, 20, Autora, Instante),
            () => DefinicaoDaDuracaoDaEntrevista.Registrar(Processo, Guid.Empty, null, 20, Autora, Instante),
            () => DefinicaoDaDuracaoDaEntrevista.Registrar(Processo, Banca, null, 20, Autora, default),
        ];

        registros.Should().AllSatisfy(static registro => registro.Should().Throw<ArgumentException>());
    }

    private static DefinicaoDaDuracaoDaEntrevista Registrar(DefinicaoDaDuracaoDaEntrevista? ultima, int minutos) =>
        DefinicaoDaDuracaoDaEntrevista.Registrar(Processo, Banca, ultima, minutos, Autora, Instante);
}
