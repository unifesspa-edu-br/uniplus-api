namespace Unifesspa.UniPlus.Autorizacao.Application.UnitTests;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Autorizacao.Application.Commands.Pedidos;
using Unifesspa.UniPlus.Autorizacao.Domain.Entities;
using Unifesspa.UniPlus.Autorizacao.Domain.Enums;
using Unifesspa.UniPlus.Autorizacao.Domain.Interfaces;
using Unifesspa.UniPlus.Autorizacao.Domain.UnitTests;
using Unifesspa.UniPlus.Autorizacao.Domain.ValueObjects;
using Unifesspa.UniPlus.Kernel.Results;

/// <summary>Quem lê a vigência do termo sob a trava compartilhada.</summary>
public sealed class FixacaoDoTermoTests
{
    private static readonly DateTimeOffset Agora = new(2026, 11, 28, 12, 0, 0, TimeSpan.Zero);

    private readonly ITermoDeConfidencialidadeRepository _termos = Substitute.For<ITermoDeConfidencialidadeRepository>();

    [Fact(DisplayName = "O pedido protegido lê a vigente sob a trava compartilhada e a fixa")]
    public async Task Ler_Protegido_LeSobATrava()
    {
        VersaoDoTermoDeConfidencialidade vigente = TermosDeTeste.Publicada();
        _termos.ObterVigenteSobTravaCompartilhadaAsync(Arg.Any<CancellationToken>()).Returns(vigente);
        PedidoDeConcessao pedido = Novo(Perfil.DaCargaInicial(TipoDeGovernanca.GestorDeAcessos));

        TermoNaCriacao termo = await LerAsync(Perfil.DaCargaInicial(TipoDeGovernanca.GestorDeAcessos), vigente.Id);
        Result resultado = pedido.FixarTermo(termo, Agora);

        resultado.IsSuccess.Should().BeTrue();
        pedido.Termo?.VersaoId.Should().Be(vigente.Id);
    }

    [Fact(DisplayName = "O pedido não protegido não lê a vigência do termo")]
    public async Task Ler_NaoProtegido_NaoTrava()
    {
        TermoNaCriacao termo = await LerAsync(ApoioDoPedido.PerfilComum(), null);

        termo.Exigido.Should().BeFalse();
        termo.Recusa().Should().BeNull();
        await _termos.DidNotReceive().ObterVigenteSobTravaCompartilhadaAsync(Arg.Any<CancellationToken>());
    }

    private Task<TermoNaCriacao> LerAsync(Perfil perfil, Guid? apresentada) =>
        new FixacaoDoTermo(_termos, ApoioDoPedido.Catalogo).LerAsync(perfil, apresentada, CancellationToken.None);

    private static PedidoDeConcessao Novo(Perfil perfil) =>
        CriacaoDoPedido.Criar(
            new PartesDoPedido(ApoioDoPedido.Betina, ApoioDoPedido.Leandro.Email),
            perfil,
            ApoioDoPedido.EscopoDe(perfil),
            new DeclaracaoDoPedido(ApoioDoPedido.Justificativa),
            ApoioDoPedido.Dominios,
            ApoioDoPedido.Catalogo,
            Agora).Value!;
}
