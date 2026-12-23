namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands.AtribuicaoDosCadastros;

using AwesomeAssertions;

using Microsoft.EntityFrameworkCore;

using Npgsql;

using NSubstitute;
using NSubstitute.ExceptionExtensions;

using Unifesspa.UniPlus.Authorization.Contracts;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.DTOs.AtribuicaoDosCadastros;
using Unifesspa.UniPlus.Selecao.Application.Permissoes;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.AcessoPelaBanca;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

public sealed class AtribuirCadastrosCommandHandlerTests
{
    [Fact]
    public async Task Handle_CadastroLivreECadastroDeOutraPessoa_PassaOsDoisNaOrdemDoPedido()
    {
        CenarioDaAtribuicaoDeTeste cenario = new();
        AvaliacaoDaConvocacao livre = cenario.NovoCadastro();
        AvaliacaoDaConvocacao deOutra = cenario.NovoCadastro(cenario.Designacao("outra"));
        Guid? anterior = deOutra.AtribuicaoVigenteId;
        List<AtribuicaoDaAvaliacao> gravadas = Gravadas(cenario);

        CadastrosAtribuidosDto atribuidos = (await cenario.AtribuirAsync(deOutra.Id, livre.Id)).Value!;

        atribuidos.AtribuidaEm.Should().Be(CenarioDaAtribuicaoDeTeste.Instante);
        atribuidos.Atribuicoes.Should().Equal(
            new CadastroAtribuidoDto(deOutra.Id, deOutra.AtribuicaoVigenteId!.Value), new CadastroAtribuidoDto(livre.Id, livre.AtribuicaoVigenteId!.Value));
        gravadas.Select(atribuicao => atribuicao.AtribuicaoAnteriorId).Should().Equal([anterior, null]);
        gravadas.Should().AllSatisfy(atribuicao => ConferirRegistro(atribuicao, cenario.Destino));
        await cenario.Unidade.Received(1).SalvarAlteracoesAsync(Arg.Any<CancellationToken>());
    }

    [Theory]
    [InlineData("MANUAL")]
    [InlineData("AUTOMATICA")]
    [InlineData("ESCOLHA_DO_AVALIADOR")]
    [InlineData(null)]
    public async Task Handle_QualquerFormaDeAtribuicaoOuNenhuma_Atribui(string? forma)
    {
        CenarioDaAtribuicaoDeTeste cenario = new(BancaQueAvaliaCadastrosDeTeste.Criar(forma: forma));

        (await cenario.AtribuirAsync(cenario.NovoCadastro().Id)).IsSuccess.Should().BeTrue();
    }

    [Fact]
    public async Task Handle_PedidoValido_CifraAntesDasTravasESoDepoisDelasLeORelogioEODado()
    {
        CenarioDaAtribuicaoDeTeste cenario = new();
        AvaliacaoDaConvocacao cadastro = cenario.NovoCadastro();

        await cenario.AtribuirAsync(cadastro.Id);

        Received.InOrder(() => CifraTravasELeituras(cenario, cadastro.Id));
    }

    [Theory]
    [InlineData(ResultadoDoAcesso.Negado)]
    [InlineData(ResultadoDoAcesso.Impedido)]
    public async Task Handle_QuemConduzPerdeOAcessoDuranteAEspera_RecusaSozinhaSemLerOsCadastros(ResultadoDoAcesso acesso)
    {
        CenarioDaAtribuicaoDeTeste cenario = new() { TextoDaJustificativa = null };
        cenario.DecidirAcesso(acesso);
        cenario.EntrarEmVigorOutraVersao();

        await ConferirSemGravarAsync(cenario, await cenario.AtribuirAsync(cenario.NovoCadastro().Id), (null, AtoDaBancaErrorCodes.DesignacaoMudou));

        await cenario.Avaliacoes.DidNotReceiveWithAnyArgs().ListarNaBancaAsync(default!, default, default);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Handle_VersaoVigenteOutraOuAusente_RecusaPorConfiguracaoAlterada(bool outraVersao)
    {
        CenarioDaAtribuicaoDeTeste cenario = new();
        if (outraVersao)
            cenario.EntrarEmVigorOutraVersao();
        else
            cenario.DefinirVigente(null);

        await ConferirSemGravarAsync(cenario, await cenario.AtribuirAsync(cenario.NovoCadastro().Id), (null, AtoDaBancaErrorCodes.ConfiguracaoMudou));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Handle_AtribuicaoMudouDuranteAEspera_Recusa(bool jaTinhaPessoa)
    {
        CenarioDaAtribuicaoDeTeste cenario = new();
        AvaliacaoDaConvocacao cadastro = cenario.NovoCadastro(jaTinhaPessoa ? cenario.Designacao("primeira") : null);
        cenario.MudarDuranteAEspera(cadastro, cenario.Designacao("segunda"));

        await ConferirSemGravarAsync(cenario, await cenario.AtribuirAsync(cadastro.Id), ("avaliacaoIds[0]", AvaliacaoDaConvocacaoErrorCodes.AtribuicaoMudou));
    }

    [Theory]
    [InlineData("ux_atribuicoes_da_avaliacao_primeira")]
    [InlineData("ux_atribuicoes_da_avaliacao_anterior")]
    [InlineData(null)]
    public async Task Handle_OutraPessoaGravouAntes_DescartaERecusaComoAtribuicaoAlterada(string? restricao)
    {
        CenarioDaAtribuicaoDeTeste cenario = new();
        cenario.Unidade.SalvarAlteracoesAsync(Arg.Any<CancellationToken>())
            .ThrowsAsync(restricao is null ? new DbUpdateConcurrencyException() : Unicidade(restricao));

        Result<CadastrosAtribuidosDto> resultado = await cenario.AtribuirAsync(cenario.NovoCadastro().Id);

        resultado.Error!.Code.Should().Be(AvaliacaoDaConvocacaoErrorCodes.AtribuicaoMudou);
        cenario.Unidade.Received(1).DescartarAlteracoesNaoSalvas();
    }

    [Fact]
    public async Task Handle_OutraRestricaoViolada_PropagaAExcecao()
    {
        CenarioDaAtribuicaoDeTeste cenario = new();
        cenario.Unidade.SalvarAlteracoesAsync(Arg.Any<CancellationToken>()).ThrowsAsync(Unicidade("ux_outra"));
        Guid cadastro = cenario.NovoCadastro().Id;

        await FluentActions.Awaiting(() => cenario.AtribuirAsync(cadastro)).Should().ThrowAsync<DbUpdateException>();
    }

    internal static async Task ConferirSemGravarAsync(
        CenarioDaAtribuicaoDeTeste cenario, Result<CadastrosAtribuidosDto> resultado, params (string? Campo, string Codigo)[] recusas)
    {
        resultado.Errors.Select(static recusa => (recusa.Field, recusa.Error.Code)).Should().Equal(recusas);
        cenario.Avaliacoes.DidNotReceiveWithAnyArgs().Adicionar(default!);
        await cenario.Unidade.DidNotReceiveWithAnyArgs().SalvarAlteracoesAsync(default);
    }

    private static void CifraTravasELeituras(CenarioDaAtribuicaoDeTeste cenario, Guid cadastro)
    {
        Guid banca = cenario.Ato.Vinculos.BancaId;
        _ = cenario.Cifrador.CifrarAsync(Arg.Any<TextoSensivel>(), Arg.Any<CancellationToken>());
        _ = cenario.Avaliacoes.ObterAtribuicoesVigentesAsync(So(cadastro), banca, Arg.Any<CancellationToken>());
        _ = cenario.Processos.TravarParaLeituraAsync(cenario.ProcessoId, Arg.Any<CancellationToken>());
        _ = cenario.Composicoes.TravarParaDecidirAsync(cenario.ProcessoId, banca, Arg.Any<CancellationToken>());
        _ = cenario.Designacoes.TravarAsync(cenario.Destino.Id, banca, Arg.Any<CancellationToken>());
        _ = cenario.Avaliacoes.TravarAsync(So(cadastro), banca, Arg.Any<CancellationToken>());
        _ = cenario.Relogio.GetUtcNow();
        _ = cenario.Verificador.AvaliarAsync(PermissaoSelecao.AvaliacoesConduzir.Requisito, Arg.Any<ResourceContext?>(), Arg.Any<CancellationToken>());
        _ = cenario.Avaliacoes.ListarNaBancaAsync(So(cadastro), banca, Arg.Any<CancellationToken>());
        _ = cenario.Avaliacoes.ContarDaDesignacaoAsync(cenario.Destino.Id, Arg.Any<CancellationToken>());
    }

    private static IReadOnlyCollection<Guid> So(Guid cadastro) => Arg.Is<IReadOnlyCollection<Guid>>(ids => ids.Single() == cadastro);

    private static List<AtribuicaoDaAvaliacao> Gravadas(CenarioDaAtribuicaoDeTeste cenario)
    {
        List<AtribuicaoDaAvaliacao> gravadas = [];
        cenario.Avaliacoes.Adicionar(Arg.Do<AtribuicaoDaAvaliacao>(gravadas.Add));
        return gravadas;
    }

    private static void ConferirRegistro(AtribuicaoDaAvaliacao atribuicao, DesignacaoNaBanca destino)
    {
        atribuicao.DesignacaoId.Should().Be(destino.Id);
        atribuicao.AtribuidaPorContaId.Should().Be(CenarioDaAtribuicaoDeTeste.Presidencia.ContaId);
        atribuicao.Justificativa.Should().BeSameAs(CenarioDaAtribuicaoDeTeste.Cifrada);
    }

    private static DbUpdateException Unicidade(string restricao) =>
        new("erro", new PostgresException("erro", "ERROR", "ERROR", "23505", constraintName: restricao));
}
