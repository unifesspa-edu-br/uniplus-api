namespace Unifesspa.UniPlus.Autorizacao.Application.UnitTests;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Autorizacao.Application.Commands.Pedidos;
using Unifesspa.UniPlus.Autorizacao.Application.DTOs;
using Unifesspa.UniPlus.Autorizacao.Application.Mappings;
using Unifesspa.UniPlus.Autorizacao.Domain.Entities;
using Unifesspa.UniPlus.Autorizacao.Domain.Enums;
using Unifesspa.UniPlus.Autorizacao.Domain.Interfaces;
using Unifesspa.UniPlus.Autorizacao.Domain.UnitTests;
using Unifesspa.UniPlus.Autorizacao.Domain.ValueObjects;
using Unifesspa.UniPlus.Kernel.Results;

/// <summary>Quem lê a vigência do termo sob a trava compartilhada, e a exceção do termo na trilha da instalação.</summary>
public sealed class FixacaoDoTermoTests
{
    private const string Emissor = "https://idp.test/realms/unifesspa";

    private static readonly Identidade Executor = new(Emissor, "0e6b9a40-1c11-4f8e-9d52-6a1f0b2c0001");

    private readonly ITermoDeResponsabilidadeRepository _termos = Substitute.For<ITermoDeResponsabilidadeRepository>();

    [Fact(DisplayName = "O pedido protegido lê a vigente sob a trava compartilhada e a fixa")]
    public async Task Fixar_Protegido_LeSobATrava()
    {
        VersaoDoTermo vigente = TermosDeTeste.Publicada();
        _termos.ObterVigenteSobTravaCompartilhadaAsync(Arg.Any<CancellationToken>()).Returns(vigente);
        PedidoDeConcessao pedido = Novo(Perfil.DaCargaInicial(TipoDeGovernanca.GestorDeAcessos));

        Result resultado = await FixarAsync(pedido, Perfil.DaCargaInicial(TipoDeGovernanca.GestorDeAcessos), vigente.Id);

        resultado.IsSuccess.Should().BeTrue();
        pedido.Termo?.VersaoId.Should().Be(vigente.Id);
    }

    [Fact(DisplayName = "O pedido não protegido não lê a vigência do termo")]
    public async Task Fixar_NaoProtegido_NaoTrava()
    {
        Result resultado = await FixarAsync(Novo(ApoioDoPedido.PerfilComum()), ApoioDoPedido.PerfilComum(), null);

        resultado.IsSuccess.Should().BeTrue();
        await _termos.DidNotReceive().ObterVigenteSobTravaCompartilhadaAsync(Arg.Any<CancellationToken>());
    }

    [Fact(DisplayName = "A trilha da instalação mostra a exceção do termo, registrada pelo sistema")]
    public async Task TrilhaDaInstalacao_MostraAExcecao()
    {
        IInstalacaoRepository instalacoes = Substitute.For<IInstalacaoRepository>();
        Instalacao instalacao = Instalacao.Iniciar(
            Executor, [Gestor("0e6b9a40-1c11-4f8e-9d52-6a1f0b2c0002"), Gestor("0e6b9a40-1c11-4f8e-9d52-6a1f0b2c0003")], Emissor, "SIPAC 123/2026", 1024, DateTimeOffset.UtcNow).Value!;
        instalacoes.ObterParaLeituraAsync(instalacao.Id, Arg.Any<CancellationToken>()).Returns(instalacao);
        instalacoes.ListarTentativasAsync(instalacao.Id, Arg.Any<CancellationToken>()).Returns([]);
        _termos.ObterExcecaoDaInstalacaoAsync(instalacao.Id, Arg.Any<CancellationToken>())
            .Returns(TermoNaInstalacao.Registrar(instalacao.Id, null, DateTimeOffset.UtcNow));

        IReadOnlyList<EventoDaTrilhaDto>? trilha = await new EventosDaInstalacao(instalacoes, _termos).ObterAsync(instalacao.Id, CancellationToken.None);

        EventoDaTrilhaDto evento = trilha!.Single(e => e.Tipo.Codigo == "INSTALACAO_SEM_ACEITE_DO_TERMO");
        (evento.Ator.Codigo, evento.Detalhe).Should().Be(("SISTEMA", "Gestores instalados antes de existir termo de responsabilidade publicado."));
    }

    private static IdentidadeInformada Gestor(string contaId) => new(Emissor, contaId, "gestor@uniplus-test.local");

    private Task<Result> FixarAsync(PedidoDeConcessao pedido, Perfil perfil, Guid? apresentada) =>
        new FixacaoDoTermo(_termos, ApoioDoPedido.Catalogo)
            .FixarAsync(pedido, perfil, apresentada, DateTimeOffset.UtcNow, CancellationToken.None);

    private static PedidoDeConcessao Novo(Perfil perfil) =>
        CriacaoDoPedido.Criar(
            new PartesDoPedido(ApoioDoPedido.Betina, ApoioDoPedido.Leandro.Email),
            perfil,
            ApoioDoPedido.EscopoDe(perfil),
            new DeclaracaoDoPedido(ApoioDoPedido.Justificativa),
            ApoioDoPedido.Dominios,
            ApoioDoPedido.Catalogo,
            DateTimeOffset.UtcNow).Value!;
}
