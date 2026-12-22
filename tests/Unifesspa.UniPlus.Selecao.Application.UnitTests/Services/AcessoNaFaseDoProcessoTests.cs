namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Services;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Authorization.Abstractions;
using Unifesspa.UniPlus.Authorization.Contracts;
using Unifesspa.UniPlus.Kernel.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Application.Permissoes;
using Unifesspa.UniPlus.Selecao.Application.Services;
using Unifesspa.UniPlus.Selecao.Contracts;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;

public sealed class AcessoNaFaseDoProcessoTests
{
    private static readonly Guid Processo = Guid.CreateVersion7();
    private static readonly Guid Fase = Guid.CreateVersion7();
    private static readonly Guid Unidade = Guid.CreateVersion7();
    private static readonly Guid[] Inscricoes = [Guid.CreateVersion7(), Guid.CreateVersion7()];
    private static readonly PermissionRequirement Permissao =
        PermissionRequirement.From("ingresso:convocacoes:consultar", ClassificacaoDeProtecao.Pessoal, "LGPD").Value!;

    private readonly IVerificadorDeAcesso _verificador = Substitute.For<IVerificadorDeAcesso>();
    private readonly IUnidadeDaFaseNaVersaoVigente _fases = Substitute.For<IUnidadeDaFaseNaVersaoVigente>();

    public AcessoNaFaseDoProcessoTests() =>
        _fases.DaFaseAsync(Processo, Fase, Arg.Any<CancellationToken>()).Returns(new UnidadeDaFase(Fase, Unidade));

    [Fact(DisplayName = "A leitura permitida gera um registro por inscrição, decidido na unidade que conduz a fase")]
    public async Task Registrar_Permitido_RegistraCadaInscricao()
    {
        DecisaoPermitida permitida = DecisaoDeAcessoDeTeste.Permitida(Permissao);
        Decidindo(permitida);

        AcessoNaFase acesso = await RegistrarAsync();

        acesso.Resultado.Should().Be(ResultadoDoAcesso.Permitido);
        acesso.Recusa.Should().BeNull();
        await _verificador.Received(1).AvaliarAsync(
            Permissao,
            Arg.Is<ResourceContext>(r => r.UnidadeProprietariaId == Unidade && r.ProcessoId == Processo
                && r.ResourceTipo == ResourceTiposSelecao.Inscricao),
            Arg.Any<CancellationToken>());
        await _verificador.Received(1).RegistrarParaCadaAsync(
            permitida, ResourceTiposSelecao.Inscricao, Inscricoes, true, Arg.Any<CancellationToken>());
    }

    [Theory(DisplayName = "A leitura não permitida registra a recusa e não registra inscrição alguma")]
    [InlineData(ResultadoDoAcesso.Negado, "ProcessoSeletivo.NaoEncontrado")]
    [InlineData(ResultadoDoAcesso.Impedido, "ProcessoSeletivo.ImpedidoPorInscricaoNoProcesso")]
    public async Task Registrar_NaoPermitido_Recusa(ResultadoDoAcesso resultado, string codigo)
    {
        Decidindo(DecisaoDeAcessoDeTeste.Tomada(resultado, Permissao));

        AcessoNaFase acesso = await RegistrarAsync();

        acesso.Resultado.Should().Be(resultado);
        acesso.Recusa!.Code.Should().Be(codigo);
        await _verificador.Received(1).RegistrarDesfechoAsync(
            Arg.Any<IReadOnlyCollection<DecisaoDeAcesso>>(), IntencaoDoRegistro.Pedido, Arg.Any<CancellationToken>());
        await _verificador.DidNotReceiveWithAnyArgs().RegistrarParaCadaAsync(default!, default!, default!, default, default);
    }

    [Fact(DisplayName = "A fase que não se resolve responde como processo inexistente, sem consultar a decisão")]
    public async Task Registrar_FaseInexistente_Recusa()
    {
        _fases.DaFaseAsync(Processo, Fase, Arg.Any<CancellationToken>()).Returns((UnidadeDaFase?)null);

        AcessoNaFase acesso = await RegistrarAsync();

        acesso.Recusa!.Code.Should().Be("ProcessoSeletivo.NaoEncontrado");
        _verificador.ReceivedCalls().Should().BeEmpty();
    }

    private void Decidindo(DecisaoDeAcesso decisao) => _verificador
        .AvaliarAsync(Permissao, Arg.Any<ResourceContext>(), Arg.Any<CancellationToken>())
        .Returns(decisao);

    private Task<AcessoNaFase> RegistrarAsync() => new AcessoNaFaseDoProcesso(_verificador, _fases)
        .RegistrarInscricoesExibidasAsync(Permissao, Processo, Fase, Inscricoes, CancellationToken.None);
}
