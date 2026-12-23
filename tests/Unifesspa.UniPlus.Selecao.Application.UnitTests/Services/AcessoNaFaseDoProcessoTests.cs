namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Services;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Authorization.Abstractions;
using Unifesspa.UniPlus.Authorization.Contracts;
using Unifesspa.UniPlus.Authorization.Projecao;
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
    private readonly IDecisoesDaRequisicao _requisicao = Substitute.For<IDecisoesDaRequisicao>();
    private readonly IPortaDePermissaoPorPar _porta = Substitute.For<IPortaDePermissaoPorPar>();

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

    [Fact(DisplayName = "O ato que não entrega o dado não registra o acesso permitido")]
    public async Task ExigirSemEntregar_Permitido_NaoRegistra()
    {
        Decidindo(DecisaoDeAcessoDeTeste.Permitida(Permissao));

        AcessoNaFase acesso = await ExigirSemEntregarAsync();

        acesso.Should().Be(new AcessoNaFase(ResultadoDoAcesso.Permitido, null));
        await _verificador.DidNotReceiveWithAnyArgs().RegistrarDesfechoAsync(default!, default, default);
    }

    [Theory(DisplayName = "O ato que não entrega o dado registra a recusa")]
    [InlineData(ResultadoDoAcesso.Negado, "ProcessoSeletivo.NaoEncontrado")]
    [InlineData(ResultadoDoAcesso.Impedido, "ProcessoSeletivo.ImpedidoPorInscricaoNoProcesso")]
    public async Task ExigirSemEntregar_NaoPermitido_RegistraARecusa(ResultadoDoAcesso resultado, string codigo)
    {
        DecisaoDeAcesso negada = DecisaoDeAcessoDeTeste.Tomada(resultado, Permissao);
        Decidindo(negada);

        AcessoNaFase acesso = await ExigirSemEntregarAsync();

        acesso.Resultado.Should().Be(resultado);
        acesso.Recusa!.Code.Should().Be(codigo);
        await _verificador.Received(1).RegistrarDesfechoAsync(
            Arg.Is<IReadOnlyCollection<DecisaoDeAcesso>>(decisoes => decisoes.Single() == negada),
            IntencaoDoRegistro.Pedido, Arg.Any<CancellationToken>());
    }

    [Fact(DisplayName = "As classes são decididas na unidade da fase, sem registro, e guardadas para a resposta")]
    public async Task DecidirClasses_SoUmaPermitida_GuardaSemRegistrar()
    {
        PermitindoSoOPessoal();

        DecisoesDaProjecao decisoes = await DecidirClassesAsync();

        decisoes.Permite(NaturezaDoItem.Dado, ClassificacaoDeProtecao.Pessoal).Should().BeTrue();
        decisoes.Permite(NaturezaDoItem.Dado, ClassificacaoDeProtecao.Sensivel).Should().BeFalse();
        _requisicao.Received(1).Guardar(decisoes);
        await _verificador.Received(1).AvaliarAsync(
            Permissao,
            Arg.Is<ResourceContext>(r => r.UnidadeProprietariaId == Unidade && r.ResourceTipo == ResourceTiposSelecao.Inscricao),
            Arg.Any<CancellationToken>());
        await _verificador.DidNotReceiveWithAnyArgs().RegistrarDesfechoAsync(default!, default, default);
    }

    [Fact(DisplayName = "Numa fase que não se resolve, nenhuma classe é permitida")]
    public async Task DecidirClasses_FaseInexistente_Nenhuma()
    {
        _fases.DaFaseAsync(Processo, Fase, Arg.Any<CancellationToken>()).Returns((UnidadeDaFase?)null);

        (await DecidirClassesAsync()).Permitidas.Should().BeEmpty();

        _verificador.ReceivedCalls().Should().BeEmpty();
    }

    private void PermitindoSoOPessoal()
    {
        PermissionRequirement sensivel = PermissionRequirement
            .From("ingresso:dados-sensiveis:consultar", ClassificacaoDeProtecao.Sensivel, "LGPD").Value!;
        _porta.Requisito(NaturezaDoItem.Dado, ClassificacaoDeProtecao.Pessoal).Returns(Permissao);
        _porta.Requisito(NaturezaDoItem.Dado, ClassificacaoDeProtecao.Sensivel).Returns(sensivel);
        Decidindo(DecisaoDeAcessoDeTeste.Permitida(Permissao));
        _verificador.AvaliarAsync(sensivel, Arg.Any<ResourceContext>(), Arg.Any<CancellationToken>())
            .Returns(DecisaoDeAcessoDeTeste.Tomada(ResultadoDoAcesso.Negado, sensivel));
    }

    private void Decidindo(DecisaoDeAcesso decisao) => _verificador
        .AvaliarAsync(Permissao, Arg.Any<ResourceContext>(), Arg.Any<CancellationToken>())
        .Returns(decisao);

    private AcessoNaFaseDoProcesso Acesso() => new(_verificador, _fases, new ProjetorDeItens(_verificador, _requisicao));

    private Task<AcessoNaFase> ExigirSemEntregarAsync() =>
        Acesso().ExigirSemEntregarDadoAsync(Permissao, Processo, Fase, CancellationToken.None);

    private Task<DecisoesDaProjecao> DecidirClassesAsync() => Acesso().DecidirClassesAsync(
        _porta,
        [(NaturezaDoItem.Dado, ClassificacaoDeProtecao.Pessoal), (NaturezaDoItem.Dado, ClassificacaoDeProtecao.Sensivel)],
        Processo, Fase, CancellationToken.None);

    private Task<AcessoNaFase> RegistrarAsync() => Acesso()
        .RegistrarInscricoesExibidasAsync(Permissao, Processo, Fase, Inscricoes, CancellationToken.None);
}
