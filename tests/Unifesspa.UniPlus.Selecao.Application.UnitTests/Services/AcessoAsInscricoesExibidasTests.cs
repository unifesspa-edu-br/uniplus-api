namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Services;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Authorization.Abstractions;
using Unifesspa.UniPlus.Authorization.Contracts;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Permissoes;
using Unifesspa.UniPlus.Selecao.Application.Services;
using Unifesspa.UniPlus.Testes.Compartilhado;

public sealed class AcessoAsInscricoesExibidasTests
{
    private static readonly ResourceContext Inscricoes =
        AcessoAoProcesso.ResourceDaInscricao(Guid.CreateVersion7(), Guid.CreateVersion7(), inscricaoId: null);

    private static readonly PermissionRequirement Consulta = PermissaoSelecao.InscricoesConsultar.Requisito;

    private readonly IVerificadorDeAcesso _verificador = Substitute.For<IVerificadorDeAcesso>();

    [Fact(DisplayName = "A decisão da classe de dado vale sem nova avaliação")]
    public async Task ComDecisaoDaClasse_NaoAvaliaAConsulta()
    {
        DecisaoPermitida daClasse = new(null!, null!, null!);

        Result<DecisaoPermitida> resultado = await DecidirAsync(daClasse);

        resultado.Value.Should().BeSameAs(daClasse);
        await _verificador.DidNotReceiveWithAnyArgs().AvaliarAsync(default!, default, default);
    }

    [Fact(DisplayName = "Sem decisão de classe vale a permissão da consulta")]
    public async Task SemDecisaoDaClasse_UsaAPermissaoDaConsulta()
    {
        DecisaoPermitida daConsulta = new(null!, null!, null!);
        _verificador.AvaliarAsync(Consulta, Inscricoes, Arg.Any<CancellationToken>()).Returns(daConsulta);

        Result<DecisaoPermitida> resultado = await DecidirAsync(null);

        resultado.Value.Should().BeSameAs(daConsulta);
        await _verificador.DidNotReceiveWithAnyArgs().RegistrarDesfechoAsync(default!, default, default);
    }

    [Fact(DisplayName = "A decisão negada é registrada e responde como processo não encontrado")]
    public async Task Negada_RegistraERecusa() =>
        await ExigirRecusaAsync(ResultadoDoAcesso.Negado, AcessoAoProcesso.NaoEncontrado().Code);

    [Fact(DisplayName = "Quem está impedido recebe a recusa por impedimento, registrada")]
    public async Task Impedida_RegistraERecusa() =>
        await ExigirRecusaAsync(ResultadoDoAcesso.Impedido, AcessoAoProcesso.ImpedidoPorInscricao.Code);

    [Fact(DisplayName = "Identidade incompleta recusa como não autenticado")]
    public async Task IdentidadeIncompleta_RecusaSemPermitir()
    {
        _verificador.AvaliarAsync(Consulta, Inscricoes, Arg.Any<CancellationToken>())
            .Returns(DecisaoDeAcessoDeTeste.Tomada(ResultadoDoAcesso.IdentidadeIncompleta, Consulta));

        Result<DecisaoPermitida> resultado = await DecidirAsync(null);

        resultado.Error!.Code.Should().Be(AcessoAoProcesso.RecusaOuNaoEncontrado(
            ResultadoDoAcesso.IdentidadeIncompleta, AcessoAoProcesso.NaoEncontrado()).Code);
        resultado.Error.Code.Should().NotBe(AcessoAoProcesso.NaoEncontrado().Code);
    }

    private async Task ExigirRecusaAsync(ResultadoDoAcesso acesso, string codigoEsperado)
    {
        _verificador.AvaliarAsync(Consulta, Inscricoes, Arg.Any<CancellationToken>())
            .Returns(DecisaoDeAcessoDeTeste.Tomada(acesso, Consulta));

        Result<DecisaoPermitida> resultado = await DecidirAsync(null);

        resultado.Error!.Code.Should().Be(codigoEsperado);
        await _verificador.Received(1).RegistrarDesfechoAsync(
            Arg.Any<IReadOnlyCollection<DecisaoDeAcesso>>(), IntencaoDoRegistro.Pedido, Arg.Any<CancellationToken>());
    }

    [Fact(DisplayName = "A falha ao registrar a negativa interrompe a consulta")]
    public async Task FalhaAoRegistrarANegativa_Propaga()
    {
        _verificador.AvaliarAsync(Consulta, Inscricoes, Arg.Any<CancellationToken>())
            .Returns(DecisaoDeAcessoDeTeste.Tomada(ResultadoDoAcesso.Negado, Consulta));
        _verificador.RegistrarDesfechoAsync(default!, default, default)
            .ReturnsForAnyArgs(_ => Task.FromException(new InvalidOperationException("Falha no registro.")));

        Func<Task> decisao = async () => await DecidirAsync(null);

        await decisao.Should().ThrowAsync<InvalidOperationException>();
    }

    [Fact(DisplayName = "Inscrição repetida gera um registro só")]
    public async Task Registrar_InscricaoRepetida_RegistraUmaVez()
    {
        Guid inscricao = Guid.CreateVersion7();

        await Acesso().RegistrarAsync(new(null!, null!, null!), [inscricao, inscricao], CancellationToken.None);

        await _verificador.Received(1).RegistrarParaCadaAsync(Arg.Any<DecisaoPermitida>(), Arg.Any<string>(),
            Arg.Is<IReadOnlyCollection<Guid>>(ids => ids.Count == 1), true, Arg.Any<CancellationToken>());
    }

    private AcessoAsInscricoesExibidas Acesso() => new(_verificador);

    private Task<Result<DecisaoPermitida>> DecidirAsync(DecisaoPermitida? daClasse) =>
        Acesso().DecidirAsync(daClasse, Consulta, Inscricoes, CancellationToken.None);
}
