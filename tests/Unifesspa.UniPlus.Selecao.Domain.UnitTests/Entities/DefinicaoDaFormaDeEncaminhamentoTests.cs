namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.Entities;

using AwesomeAssertions;

using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

public sealed class DefinicaoDaFormaDeEncaminhamentoTests
{
    private static readonly Guid Processo = Guid.CreateVersion7();
    private static readonly Guid Banca = Guid.CreateVersion7();
    private static readonly DateTimeOffset Instante = new DateTimeOffset(2027, 1, 20, 9, 30, 0, TimeSpan.FromHours(-3)).AddTicks(7);
    private static readonly PessoaDaBanca Autora = new("emissor", "conta-da-unidade", "Fernanda Drumond");

    [Fact(DisplayName = "A primeira definição é a de número 1, sem forma anterior, com a autoria e o instante em UTC na precisão do banco")]
    public void Registrar_Primeira_GuardaOsDados()
    {
        DefinicaoDaFormaDeEncaminhamento definicao = Registrar(FormaEmVigor.SemDefinicao, FormaDeEncaminhamento.Manual);

        (definicao.ProcessoSeletivoId, definicao.BancaId, definicao.Numero).Should().Be((Processo, Banca, 1));
        (definicao.FormaAnterior, definicao.Forma).Should().Be((null, FormaDeEncaminhamento.Manual));
        (definicao.DefinidaPorEmissor, definicao.DefinidaPorContaId, definicao.DefinidaPorNome).Should()
            .Be((Autora.Emissor, Autora.ContaId, Autora.Nome));
        definicao.Id.Should().NotBeEmpty();
        definicao.DefinidaEm.Should().BeExactly(new DateTimeOffset(2027, 1, 20, 12, 30, 0, TimeSpan.Zero));
    }

    [Fact(DisplayName = "A definição seguinte guarda a forma anterior e passa a ser a que vale")]
    public void Registrar_Seguinte_GuardaAAnterior()
    {
        FormaEmVigor primeira = Registrar(FormaEmVigor.SemDefinicao, FormaDeEncaminhamento.Automatica).ComoFormaEmVigor();
        DefinicaoDaFormaDeEncaminhamento segunda = Registrar(primeira, FormaDeEncaminhamento.Manual);

        segunda.Numero.Should().Be(2);
        segunda.FormaAnterior.Should().Be(FormaDeEncaminhamento.Automatica);
        segunda.ComoFormaEmVigor().Should().Be(new FormaEmVigor(FormaDeEncaminhamento.Manual, 2));
    }

    [Fact(DisplayName = "Repetir a forma já definida é erro de programação")]
    public void Registrar_FormaRepetida_Lanca() =>
        FluentActions.Invoking(() => Registrar(new FormaEmVigor(FormaDeEncaminhamento.Automatica, 1), FormaDeEncaminhamento.Automatica))
            .Should().Throw<ArgumentException>().WithParameterName("forma");

    [Fact(DisplayName = "A forma que não existe é erro de programação")]
    public void Registrar_FormaDesconhecida_Lanca() =>
        FluentActions.Invoking(() => Registrar(FormaEmVigor.SemDefinicao, (FormaDeEncaminhamento)9))
            .Should().Throw<ArgumentOutOfRangeException>().WithParameterName("forma");

    [Fact(DisplayName = "Faltar o processo, a banca ou o instante é erro de programação")]
    public void Registrar_SemIdentificacaoOuInstante_Lanca()
    {
        Action[] registros =
        [
            () => DefinicaoDaFormaDeEncaminhamento.Registrar(Guid.Empty, Banca, FormaEmVigor.SemDefinicao, FormaDeEncaminhamento.Manual, Autora, Instante),
            () => DefinicaoDaFormaDeEncaminhamento.Registrar(Processo, Guid.Empty, FormaEmVigor.SemDefinicao, FormaDeEncaminhamento.Manual, Autora, Instante),
            () => DefinicaoDaFormaDeEncaminhamento.Registrar(Processo, Banca, FormaEmVigor.SemDefinicao, FormaDeEncaminhamento.Manual, Autora, default),
        ];

        registros.Should().AllSatisfy(static registro => registro.Should().Throw<ArgumentOutOfRangeException>());
    }

    private static DefinicaoDaFormaDeEncaminhamento Registrar(FormaEmVigor emVigor, FormaDeEncaminhamento forma) =>
        DefinicaoDaFormaDeEncaminhamento.Registrar(Processo, Banca, emVigor, forma, Autora, Instante);
}
