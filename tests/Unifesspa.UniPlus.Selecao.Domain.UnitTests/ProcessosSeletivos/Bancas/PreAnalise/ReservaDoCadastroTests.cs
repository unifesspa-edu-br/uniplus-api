namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.Bancas.PreAnalise;

using AwesomeAssertions;

using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas.PreAnalise;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

public sealed class ReservaDoCadastroTests
{
    private static readonly DesignacaoNaBanca Quem = Designacao("quem-pre-analisou");
    private static readonly DesignacaoNaBanca Outra = Designacao("outra-pessoa");

    [Fact]
    public void Reservado_AQuemConcluiu_RecusaSoAsOutrasPessoas()
    {
        ReservaDoCadastro reserva = ReservaDoCadastro.De([Pessoa("quem-pre-analisou")], [Quem, Outra]);

        reserva.Designacoes.Should().Equal(Quem.Id);
        reserva.RecusaParaAssumir(Quem.Id).Should().BeNull();
        reserva.RecusaParaAssumir(Outra.Id)!.Code.Should().Be(AvaliacaoDaConvocacaoErrorCodes.Reservada);
    }

    [Fact]
    public void Livre_QuandoNinguemConcluiu()
    {
        ReservaDoCadastro reserva = ReservaDoCadastro.De([], [Quem, Outra]);

        reserva.Existe.Should().BeFalse();
        reserva.RecusaParaAssumir(Outra.Id).Should().BeNull();
    }

    [Fact]
    public void Livre_QuandoQuemConcluiuNaoEstaEmExercicio()
    {
        ReservaDoCadastro reserva = ReservaDoCadastro.De([Pessoa("quem-pre-analisou")], [Outra]);

        reserva.Existe.Should().BeFalse();
        reserva.RecusaParaAssumir(Outra.Id).Should().BeNull();
    }

    [Fact]
    public void Reservado_ATodosQueConcluiramEEstaoEmExercicio()
    {
        DesignacaoNaBanca terceira = Designacao("terceira-pessoa");

        ReservaDoCadastro reserva = ReservaDoCadastro.De(
            [Pessoa("quem-pre-analisou"), Pessoa("outra-pessoa")], [Quem, Outra, terceira]);

        reserva.Designacoes.Should().BeEquivalentTo([Quem.Id, Outra.Id]);
        reserva.RecusaParaAssumir(Outra.Id).Should().BeNull();
        reserva.RecusaParaAssumir(terceira.Id).Should().NotBeNull();
    }

    [Theory]
    [InlineData("emissor-de-teste", "quem-pre-analisou", "Nome que mudou", true)]
    [InlineData("outro-emissor", "quem-pre-analisou", null, false)]
    public void APessoa_EOEmissorComAConta_NaoONome(string emissor, string conta, string? nome, bool reservado)
    {
        ReservaDoCadastro reserva = ReservaDoCadastro.De([new PessoaDaBanca(emissor, conta, nome)], [Quem]);

        reserva.ReservadoA(Quem.Id).Should().Be(reservado);
    }

    private static PessoaDaBanca Pessoa(string conta) => new("emissor-de-teste", conta);

    private static DesignacaoNaBanca Designacao(string conta) => DesignacaoNaBanca.Criar(Guid.CreateVersion7(), Pessoa(conta),
        TitularidadeNaBanca.Titular, FuncaoNaBanca.Integrante, new DateTimeOffset(2027, 1, 4, 12, 0, 0, TimeSpan.Zero));
}
