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

    private static readonly DateTimeOffset Agora = new(2026, 11, 28, 12, 0, 0, TimeSpan.Zero);

    private static readonly Identidade Executor = new(Emissor, "0e6b9a40-1c11-4f8e-9d52-6a1f0b2c0001");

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

    [Fact(DisplayName = "A trilha da instalação mostra a exceção do termo, registrada pelo sistema")]
    public async Task TrilhaDaInstalacao_MostraAExcecao()
    {
        IInstalacaoRepository instalacoes = Substitute.For<IInstalacaoRepository>();
        Instalacao instalacao = Instalacao.Iniciar(
            Executor, [Gestor("0e6b9a40-1c11-4f8e-9d52-6a1f0b2c0002"), Gestor("0e6b9a40-1c11-4f8e-9d52-6a1f0b2c0003")], Emissor, "SIPAC 123/2026", 1024, Agora).Value!;
        instalacoes.ObterParaLeituraAsync(instalacao.Id, Arg.Any<CancellationToken>()).Returns(instalacao);
        instalacoes.ListarTentativasAsync(instalacao.Id, Arg.Any<CancellationToken>()).Returns([]);
        _termos.ObterExcecaoDaInstalacaoAsync(instalacao.Id, Arg.Any<CancellationToken>())
            .Returns(TermoNaInstalacao.Registrar(instalacao.Id, null, Agora));

        IReadOnlyList<EventoDaTrilhaDto>? trilha = await new EventosDaInstalacao(instalacoes, _termos).ObterAsync(instalacao.Id, CancellationToken.None);

        EventoDaTrilhaDto evento = trilha!.Single(e => e.Tipo.Codigo == "INSTALACAO_SEM_ACEITE_DO_TERMO");
        (evento.Ator.Codigo, evento.Detalhe).Should().Be(("SISTEMA", "Gestores instalados antes de existir termo de responsabilidade publicado."));
    }

    private static IdentidadeInformada Gestor(string contaId) => new(Emissor, contaId, "gestor@uniplus-test.local");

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
