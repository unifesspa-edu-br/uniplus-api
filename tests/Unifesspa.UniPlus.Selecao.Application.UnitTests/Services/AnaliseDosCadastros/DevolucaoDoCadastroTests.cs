namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.AnaliseDosCadastros;

using System.Text.Json;

using AwesomeAssertions;

using Microsoft.EntityFrameworkCore;

using Npgsql;

using NSubstitute;
using NSubstitute.ExceptionExtensions;

using Unifesspa.UniPlus.Authorization.Abstractions;
using Unifesspa.UniPlus.Authorization.Contracts;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.DTOs.AnaliseDosCadastros;
using Unifesspa.UniPlus.Selecao.Application.Permissoes;
using Unifesspa.UniPlus.Selecao.Application.Services.AnaliseDosCadastros;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.AcessoPelaBanca;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas.AnaliseDosDocumentos;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>O preparo, a conferência sob os bloqueios e a gravação da devolução de um cadastro.</summary>
public sealed class DevolucaoDoCadastroTests
{
    [Fact]
    public async Task Devolver_CadastroComParecer_VoltaAEmAnaliseComAMesmaPessoaERegistraADevolucao()
    {
        CenarioDaDevolucaoDeTeste cenario = await CenarioDaDevolucaoDeTeste.ComParecerAsync();

        CadastroDevolvidoDto devolvido = (await cenario.DevolverAsync()).Value!;

        (devolvido.Situacao, devolvido.DevolvidaEm, devolvido.ETag).Should()
            .Be(("EM_ANALISE", CenarioDoParecerDeTeste.Instante, cenario.ETagDepois));
        cenario.Parecer.Avaliacao.ParecerVigenteId.Should().BeNull();
        cenario.Parecer.Avaliacao.DesignacaoId.Should().Be(cenario.Parecer.Designacao.Id);
        cenario.Parecer.Avaliacoes.Received(1).AdicionarDevolucao(Arg.Is<DevolucaoDaAvaliacao>(devolucao => devolucao.Id == devolvido.DevolucaoId));
        await cenario.Parecer.Unidade.Received(1).SalvarAlteracoesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Devolver_CadastroComParecer_RenovaAVersaoDaLinhaAntesDeSalvar()
    {
        CenarioDaDevolucaoDeTeste cenario = await CenarioDaDevolucaoDeTeste.ComParecerAsync();

        (await cenario.DevolverAsync()).IsSuccess.Should().BeTrue();

        Received.InOrder(() =>
        {
            cenario.Parecer.Avaliacoes.RenovarVersaoDaLinha(cenario.Parecer.Avaliacao);
            _ = cenario.Parecer.Unidade.SalvarAlteracoesAsync(Arg.Any<CancellationToken>());
        });
    }

    [Fact]
    public async Task Devolver_LimiteDeQuemAvaliaJaCheio_AceitaSemContarOsCadastrosDela()
    {
        CenarioDaDevolucaoDeTeste cenario = await CenarioDaDevolucaoDeTeste.ComParecerAsync();
        cenario.Parecer.Avaliacoes.ContarDaDesignacaoAsync(cenario.Parecer.Designacao.Id, Arg.Any<CancellationToken>()).Returns(int.MaxValue);

        (await cenario.DevolverAsync()).IsSuccess.Should().BeTrue();

        await cenario.Parecer.Avaliacoes.DidNotReceiveWithAnyArgs().ContarDaDesignacaoAsync(default, default);
    }

    [Fact]
    public async Task Devolver_EnvioDaConvocacaoAindaAberto_Aceita()
    {
        CenarioDaDevolucaoDeTeste cenario = await CenarioDaDevolucaoDeTeste.ComParecerAsync();
        cenario.Parecer.EncerrarOEnvioEm(CenarioDoParecerDeTeste.Instante.AddDays(2));

        (await cenario.DevolverAsync()).IsSuccess.Should().BeTrue();
    }

    [Fact]
    public async Task Devolver_TodasAsRecusas_DevolveASequenciaCompletaSemGravar()
    {
        CenarioDaDevolucaoDeTeste cenario = CenarioComTudoRecusado();

        Result<CadastroDevolvidoDto> resultado = await cenario.DevolverAsync(cenario.Comando("\"outra\"", " "));

        Codigos(resultado).Should().Equal(
            AtoDaBancaErrorCodes.ConfiguracaoMudou,
            AvaliacaoDaConvocacaoErrorCodes.ResultadoPublicado,
            AvaliacaoDaConvocacaoErrorCodes.NaoConcluida,
            InscricaoErrorCodes.InscricaoCancelada,
            AvaliacaoDaConvocacaoErrorCodes.PrecondicaoFalhou,
            AvaliacaoDaConvocacaoErrorCodes.JustificativaInvalida);
        resultado.Errors[^1].Field.Should().Be("justificativa");
        cenario.Parecer.Avaliacoes.DidNotReceiveWithAnyArgs().AdicionarDevolucao(default!);
        await cenario.Parecer.Unidade.DidNotReceive().SalvarAlteracoesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Devolver_SemPermissaoDeConduzir_RecusaSozinhaSemLerOCadastro()
    {
        CenarioDaDevolucaoDeTeste cenario = CenarioComTudoRecusado();
        NegarAConducao(cenario.Parecer);

        Codigos(await cenario.DevolverAsync(cenario.Comando("\"outra\"", " "))).Should().Equal(AtoDaBancaErrorCodes.DesignacaoMudou);

        await cenario.Parecer.Avaliacoes.DidNotReceiveWithAnyArgs().ObterNaBancaAsync(default, default, default);
        await cenario.Parecer.Cadastros.DidNotReceiveWithAnyArgs().ListarEncerradasAsync(default, default!, default);
    }

    [Theory(DisplayName = "A banca encerrada não devolve cadastro, e a recusa sai sozinha")]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Devolver_BancaEncerrada_RecusaSozinhaSemGravar(bool poderiaDevolver)
    {
        CenarioDaDevolucaoDeTeste cenario = poderiaDevolver ? await CenarioDaDevolucaoDeTeste.ComParecerAsync() : CenarioComTudoRecusado();
        cenario.Parecer.EncerrarABanca();

        Codigos(await cenario.DevolverAsync()).Should().Equal(CadastroDaBancaErrorCodes.BancaEncerrada);

        cenario.Parecer.Avaliacoes.DidNotReceiveWithAnyArgs().AdicionarDevolucao(default!);
        await cenario.Parecer.Unidade.DidNotReceive().SalvarAlteracoesAsync(Arg.Any<CancellationToken>());
    }

    [Fact(DisplayName = "O encerramento da banca é lido depois do bloqueio dela")]
    public async Task Devolver_BancaEncerradaDuranteAEspera_Recusa()
    {
        CenarioDaDevolucaoDeTeste cenario = await CenarioDaDevolucaoDeTeste.ComParecerAsync();
        cenario.Composicoes.WhenForAnyArgs(static composicoes => composicoes.TravarParaDecidirAsync(default, default, default))
            .Do(_ => cenario.Parecer.EncerrarABanca());

        Codigos(await cenario.DevolverAsync()).Should().Equal(CadastroDaBancaErrorCodes.BancaEncerrada);
    }

    [Fact]
    public async Task Devolver_CadastroQueSaiuDaBanca_RecusaSozinha()
    {
        CenarioDaDevolucaoDeTeste cenario = CenarioComTudoRecusado();
        cenario.Parecer.RetirarOCadastroDaBanca();

        Codigos(await cenario.DevolverAsync(cenario.Comando("\"outra\"", " "))).Should().Equal(AvaliacaoDaConvocacaoErrorCodes.NaoEncontrada);
    }

    [Fact]
    public async Task Devolver_InscricaoCanceladaDepoisDoParecer_RecusaSemRetirarOParecer()
    {
        CenarioDaDevolucaoDeTeste cenario = await CenarioDaDevolucaoDeTeste.ComParecerAsync();
        cenario.Parecer.CancelarAInscricao();

        Codigos(await cenario.DevolverAsync()).Should().Equal(InscricaoErrorCodes.InscricaoCancelada);
        cenario.Parecer.Avaliacao.ParecerVigenteId.Should().NotBeNull();
        await cenario.Parecer.Unidade.DidNotReceive().SalvarAlteracoesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Devolver_EnvioQueChegouDepoisDaLeitura_RecusaPelaVersaoDoCadastro()
    {
        CenarioDaDevolucaoDeTeste cenario = await CenarioDaDevolucaoDeTeste.ComParecerAsync();
        cenario.ReceberEnvios(2);

        Codigos(await cenario.DevolverAsync()).Should().Equal(AvaliacaoDaConvocacaoErrorCodes.PrecondicaoFalhou);
        cenario.Parecer.Avaliacao.ParecerVigenteId.Should().NotBeNull();
    }

    [Theory]
    [InlineData(null)]
    [InlineData("ux_devolucoes_da_avaliacao_parecer")]
    [InlineData("ux_devolucoes_da_avaliacao_votacao")]
    public async Task Devolver_AlteracaoAoMesmoTempo_RecusaPelaVersaoEDescartaONaoSalvo(string? restricao)
    {
        CenarioDaDevolucaoDeTeste cenario = await CenarioDaDevolucaoDeTeste.ComParecerAsync();
        cenario.Parecer.Unidade.SalvarAlteracoesAsync(Arg.Any<CancellationToken>()).ThrowsAsync(restricao is null
            ? new DbUpdateConcurrencyException()
            : new DbUpdateException("erro", new PostgresException("erro", "ERROR", "ERROR", "23505", constraintName: restricao)));

        Codigos(await cenario.DevolverAsync()).Should().Equal(AvaliacaoDaConvocacaoErrorCodes.PrecondicaoFalhou);

        cenario.Parecer.Unidade.Received(1).DescartarAlteracoesNaoSalvas();
    }

    [Theory]
    [InlineData(null)]
    [InlineData("   ")]
    [InlineData("longa")]
    public async Task Preparar_JustificativaInvalida_RecusaNoCampoSemCifrar(string? justificativa)
    {
        CenarioDaDevolucaoDeTeste cenario = new();
        string? informada = justificativa == "longa" ? new string('a', TextoSensivel.TamanhoMaximoEmCaracteres + 1) : justificativa;

        Result<DevolucaoPreparada> preparada = await cenario.PrepararAsync(informada);

        preparada.Errors.Should().ContainSingle().Which.Should().Match<FieldError>(
            recusa => recusa.Field == "justificativa" && recusa.Error.Code == AvaliacaoDaConvocacaoErrorCodes.JustificativaInvalida);
        await cenario.Parecer.Cifrador.DidNotReceive().CifrarAsync(Arg.Any<ConteudoDaDevolucao>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Preparar_JustificativaValida_CifraComOIdentificadorDaDevolucao()
    {
        CenarioDaDevolucaoDeTeste cenario = new();

        DevolucaoPreparada preparada = (await cenario.PrepararAsync()).Value!;

        await cenario.Parecer.Cifrador.Received(1).CifrarAsync(
            Arg.Is<ConteudoDaDevolucao>(conteudo => conteudo.DevolucaoId == preparada.DevolucaoId), Arg.Any<CancellationToken>());
    }

    [Fact]
    public void Impressao_DoComando_NaoLevaAJustificativa()
    {
        CenarioDaDevolucaoDeTeste cenario = new();

        cenario.Comando().ToString().Should().NotContain(CenarioDaDevolucaoDeTeste.Justificativa);
    }

    [Fact]
    public void Resposta_DaDevolucao_SerializaSemAVersaoNoCorpo()
    {
        CadastroDevolvidoDto devolvido = new(Guid.CreateVersion7(), Guid.CreateVersion7(), CenarioDoParecerDeTeste.Instante, "EM_ANALISE", "\"versao\"");

        JsonSerializer.Serialize(devolvido, JsonSerializerOptions.Web).Should()
            .Contain("\"situacao\":\"EM_ANALISE\"").And.NotContain("versao").And.NotContain("eTag");
    }

    // Sem parecer, com outra versão em vigor, o resultado publicado e a inscrição cancelada: com outro ETag e sem justificativa, são todas.
    private static CenarioDaDevolucaoDeTeste CenarioComTudoRecusado()
    {
        CenarioDaDevolucaoDeTeste cenario = new();
        cenario.Parecer.EntrarEmVigorOutraVersao();
        cenario.Parecer.PublicarResultado();
        cenario.Parecer.CancelarAInscricao();
        return cenario;
    }

    // Continua com a permissão de avaliar: só a de conduzir é negada.
    private static void NegarAConducao(CenarioDoParecerDeTeste cenario) => cenario.Verificador
        .AvaliarAsync(Arg.Any<PermissionRequirement>(), Arg.Any<ResourceContext?>(), Arg.Any<CancellationToken>())
        .Returns(chamada =>
        {
            PermissionRequirement pedida = chamada.Arg<PermissionRequirement>();
            ResultadoDoAcesso resultado = pedida.Permissao == PermissaoSelecao.AvaliacoesConduzir.Codigo
                ? ResultadoDoAcesso.Negado
                : ResultadoDoAcesso.Permitido;
            return DecisaoDeAcessoDeTeste.Tomada(resultado, pedida, chamada.Arg<ResourceContext?>());
        });

    private static IEnumerable<string> Codigos<T>(Result<T> resultado) => resultado.Errors.Select(static recusa => recusa.Error.Code);
}
