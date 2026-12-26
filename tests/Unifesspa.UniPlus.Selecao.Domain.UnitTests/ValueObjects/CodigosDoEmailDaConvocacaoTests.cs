namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ValueObjects;

using AwesomeAssertions;

using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

public sealed class CodigosDoEmailDaConvocacaoTests
{
    private const string Endereco = "fernanda.drumond@gmail.com";

    private static readonly DateTimeOffset Inicio = new(2026, 2, 2, 12, 0, 0, TimeSpan.Zero);
    private static readonly TimeSpan Intervalo = TimeSpan.FromMinutes(2);
    private static readonly byte[] Resumo = [1, 2, 3];

    [Fact(DisplayName = "Sem pedido, o próximo é o primeiro e já se aceita")]
    public void SemPedidos()
    {
        CodigosDoEmailDaConvocacao codigos = new([]);

        codigos.Ultimo.Should().BeNull();
        codigos.ProximoNumero.Should().Be(1);
        codigos.ProximoPedidoAPartirDe(Inicio, Intervalo, limiteEm24Horas: 10).Should().BeNull();
    }

    [Fact(DisplayName = "O último é o de maior número, em qualquer ordem de leitura")]
    public void Ultimo_EhODeMaiorNumero()
    {
        CodigosDoEmailDaConvocacao codigos = new([Pedido(2, Inicio.AddMinutes(5)), Pedido(1, Inicio)]);

        codigos.Ultimo!.Numero.Should().Be(2);
        codigos.ProximoNumero.Should().Be(3);
    }

    [Fact(DisplayName = "O endereço confirmado continua confirmado depois de outro pedido, sem diferenciar maiúsculas")]
    public void Confirmacao_ValeParaOEndereco()
    {
        ConfirmacaoDoEmailDaBanca primeiro = Pedido(1, Inicio);
        primeiro.Conferir(Resumo, Inicio.AddMinutes(1));
        CodigosDoEmailDaConvocacao codigos = new([primeiro, Pedido(2, Inicio.AddMinutes(5), "outro@gmail.com")]);

        codigos.EstaConfirmado(" Fernanda.Drumond@GMAIL.com ").Should().BeTrue();
        codigos.EstaConfirmado("outro@gmail.com").Should().BeFalse();
        codigos.EstaConfirmado(null).Should().BeFalse();
    }

    [Fact(DisplayName = "Dentro do intervalo, o próximo pedido espera o fim dele")]
    public void Intervalo_EntrePedidos()
    {
        CodigosDoEmailDaConvocacao codigos = new([Pedido(1, Inicio)]);

        codigos.ProximoPedidoAPartirDe(Inicio.AddMinutes(1), Intervalo, 10).Should().Be(Inicio.AddMinutes(2));
        codigos.ProximoPedidoAPartirDe(Inicio.AddMinutes(2), Intervalo, 10).Should().BeNull();
    }

    [Fact(DisplayName = "No limite de pedidos em 24 horas, o próximo espera o mais antigo deles sair do período")]
    public void Limite_EmVinteEQuatroHoras()
    {
        CodigosDoEmailDaConvocacao codigos = new(
            [Pedido(1, Inicio), Pedido(2, Inicio.AddHours(1)), Pedido(3, Inicio.AddHours(2)), Pedido(4, Inicio.AddHours(3))]);

        codigos.ProximoPedidoAPartirDe(Inicio.AddHours(4), Intervalo, limiteEm24Horas: 3).Should().Be(Inicio.AddHours(25));
        codigos.ProximoPedidoAPartirDe(Inicio.AddHours(25), Intervalo, limiteEm24Horas: 3).Should().BeNull();
        codigos.ProximoPedidoAPartirDe(Inicio.AddHours(4), Intervalo, limiteEm24Horas: 5).Should().BeNull();
    }

    private static ConfirmacaoDoEmailDaBanca Pedido(int numero, DateTimeOffset enviadoEm, string endereco = Endereco) =>
        ConfirmacaoDoEmailDaBanca.Pedir(
            Guid.CreateVersion7(), new(Guid.CreateVersion7(), Guid.CreateVersion7(), numero, endereco, Guid.CreateVersion7()),
            Resumo, new(enviadoEm, TimeSpan.FromMinutes(15), Tentativas: 5));
}
