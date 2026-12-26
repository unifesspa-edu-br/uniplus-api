namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.CadastrosDaBanca;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Application.Abstractions.Authentication;
using Unifesspa.UniPlus.Authorization.Contracts;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Commands.ComposicaoDasBancas;
using Unifesspa.UniPlus.Selecao.Application.Permissoes;
using Unifesspa.UniPlus.Selecao.Application.Services;
using Unifesspa.UniPlus.Selecao.Application.Services.AcessoPelaBanca;
using Unifesspa.UniPlus.Selecao.Application.Services.CadastrosDaBanca;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.TestSupport;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

public sealed class QuemLeOsCadastrosTests
{
    private static readonly PessoaDaBanca Pessoa = new("emissor-de-teste", "avaliadora");

    private readonly Guid _processoId = Guid.CreateVersion7();
    private readonly IDesignacoesDeQuemAvaliaRepository _designacoes = Substitute.For<IDesignacoesDeQuemAvaliaRepository>();
    private readonly AtoAutorizadoDaBanca _ato = Ato();

    [Fact]
    public async Task Identificar_SemNenhumaDasDuasPermissoes_RegistraAsDuasNumaVezSo()
    {
        Designar();
        DecisoesDeAcessoDeTeste acesso = Acesso();

        Result<LeitorDosCadastros> resultado = await Quem(acesso).IdentificarAsync(_ato, _processoId, CancellationToken.None);

        resultado.Error.Should().Be(AcessoAoProcesso.NaoEncontrado());
        Registradas(acesso).Should().ContainSingle().Which.Should().Equal(
            PermissaoSelecao.AvaliacoesConduzir.Requisito, PermissaoSelecao.AvaliacoesAvaliar.Requisito);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Identificar_ComAPermissaoDeAvaliar_NaoRegistraRecusa(bool designada)
    {
        if (designada) Designar();
        DecisoesDeAcessoDeTeste acesso = Acesso(PermissaoSelecao.AvaliacoesAvaliar);

        await Quem(acesso).IdentificarAsync(_ato, _processoId, CancellationToken.None);

        Registradas(acesso).Should().BeEmpty();
    }

    [Fact]
    public async Task IdentificarSemRegistrar_SemNenhumaPermissao_NaoRegistra()
    {
        DecisoesDeAcessoDeTeste acesso = Acesso();

        await Quem(acesso).IdentificarSemRegistrarAsync(_ato, _processoId, CancellationToken.None);

        Registradas(acesso).Should().BeEmpty();
    }

    [Fact]
    public async Task IdentificarQuemConduz_QuemSoAvalia_RegistraARecusaDeConduzir()
    {
        Designar();
        DecisoesDeAcessoDeTeste acesso = Acesso(PermissaoSelecao.AvaliacoesAvaliar);

        Result<LeitorDosCadastros> resultado = await Quem(acesso).IdentificarQuemConduzAsync(_ato, _processoId, CancellationToken.None);

        resultado.Error.Should().Be(AtoAutorizadoDaBanca.DesignacaoMudou);
        Registradas(acesso).Should().ContainSingle().Which.Should().Equal(PermissaoSelecao.AvaliacoesConduzir.Requisito);
    }

    [Fact]
    public async Task IdentificarQuemConduz_SemNenhumaPermissao_RegistraCadaUmaUmaVez()
    {
        DecisoesDeAcessoDeTeste acesso = Acesso();

        await Quem(acesso).IdentificarQuemConduzAsync(_ato, _processoId, CancellationToken.None);

        Registradas(acesso).Should().ContainSingle().Which.Should().HaveCount(2);
    }

    [Fact]
    public async Task Identificar_SemRecursoDaBancaAConferir_RespondeComoCadastroInexistenteSemRegistrar()
    {
        Designar();
        DecisoesDeAcessoDeTeste acesso = Acesso(PermissaoSelecao.AvaliacoesConduzir);

        Result<LeitorDosCadastros> resultado = await Quem(acesso).IdentificarAsync(_ato, Guid.Empty, CancellationToken.None);

        resultado.Error.Should().Be(AcessoAoProcesso.NaoEncontrado());
        Registradas(acesso).Should().BeEmpty();
    }

    private static AtoAutorizadoDaBanca Ato()
    {
        Guid fase = Guid.CreateVersion7();
        Guid versao = Guid.CreateVersion7();
        return new(versao, new UnidadeDaFase(fase, Guid.CreateVersion7()), Guid.CreateVersion7(),
            VinculosDaBanca.From(fase, Guid.CreateVersion7(), null, versao).Value!);
    }

    // Cada chamada ao registro, com as permissões recusadas que levou.
    private static IEnumerable<IEnumerable<PermissionRequirement>> Registradas(DecisoesDeAcessoDeTeste acesso) =>
        [.. acesso.Verificador.ReceivedCalls()
            .Where(static chamada => chamada.GetMethodInfo().Name == nameof(acesso.Verificador.RegistrarDesfechoAsync))
            .Select(static chamada => ((IReadOnlyCollection<DecisaoDeAcesso>)chamada.GetArguments()[0]!)
                .Cast<DecisaoNegada>().Select(static negada => negada.Requisito))];

    private DecisoesDeAcessoDeTeste Acesso(params PermissaoSelecao[] permissoes) =>
        new DecisoesDeAcessoDeTeste("avaliadora", permissoes).DesignadaA(_ato.Vinculos.BancaId);

    private void Designar()
    {
        DesignacaoNaBanca designacao = DesignacaoNaBanca.Criar(_ato.Vinculos.BancaId, Pessoa, TitularidadeNaBanca.Titular,
            FuncaoNaBanca.Integrante, DateTimeOffset.UtcNow.AddDays(-1), null);
        _designacoes.ObterEmExercicioAsync(_ato.Vinculos.BancaId, Pessoa, Arg.Any<DateTimeOffset>(), Arg.Any<CancellationToken>())
            .Returns(designacao);
    }

    private QuemLeOsCadastros Quem(DecisoesDeAcessoDeTeste acesso)
    {
        IUserContext usuario = Substitute.For<IUserContext>();
        usuario.Issuer.Returns(Pessoa.Emissor);
        usuario.UserId.Returns(Pessoa.ContaId);
        return new(acesso.Verificador, _designacoes, new AutoriaDoAto(usuario, TimeProvider.System));
    }
}
