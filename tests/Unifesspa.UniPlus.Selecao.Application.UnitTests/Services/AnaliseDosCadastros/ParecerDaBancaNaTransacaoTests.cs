namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.AnaliseDosCadastros;

using System.Text.Json;

using AwesomeAssertions;

using Microsoft.EntityFrameworkCore;

using Npgsql;

using NSubstitute;
using NSubstitute.ExceptionExtensions;

using Unifesspa.UniPlus.Authorization.Contracts;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.DTOs.AnaliseDosCadastros;
using Unifesspa.UniPlus.Selecao.Application.Services.AnaliseDosCadastros;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.TestSupport;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas.AnaliseDosDocumentos;

/// <summary>O preparo, a conferência sob os bloqueios e a gravação do parecer.</summary>
public sealed class ParecerDaBancaNaTransacaoTests
{
    [Fact]
    public async Task Conferir_CadastroEmDia_LiberaOCadastroComADesignacaoDeQuemAvalia()
    {
        CenarioDoParecerDeTeste cenario = new();

        Result<CadastroLiberado> resultado = await cenario.ConferirAsync();

        resultado.Errors.Should().BeEmpty();
        resultado.Value!.Designacao.Should().Be(cenario.Designacao);
    }

    [Fact]
    public async Task Conferir_DesignacaoQueMudou_RecusaSozinhaSemLerOCadastro()
    {
        CenarioDoParecerDeTeste cenario = CenarioDoParecerDeTeste.ComTudoRecusado();
        cenario.DecidirAcesso(ResultadoDoAcesso.Negado);

        Result<CadastroLiberado> resultado = await cenario.ConferirAsync(cenario.Pedido("\"outra\""), Vazio(cenario));

        Codigos(resultado).Should().Equal(AtoDaBancaErrorCodes.DesignacaoMudou);
        await cenario.Avaliacoes.DidNotReceiveWithAnyArgs().ObterNaBancaAsync(default, default, default);
    }

    [Fact]
    public async Task Conferir_CadastroQueSaiuDaBanca_RecusaSozinha()
    {
        CenarioDoParecerDeTeste cenario = CenarioDoParecerDeTeste.ComTudoRecusado();
        cenario.RetirarOCadastroDaBanca();

        Codigos(await cenario.ConferirAsync(cenario.Pedido("\"outra\""), Vazio(cenario))).Should().Equal(AvaliacaoDaConvocacaoErrorCodes.NaoEncontrada);
    }

    [Fact]
    public async Task Conferir_TodasAsRecusasDaSituacaoSemEnvio_DevolveASequenciaCompletaSemConferirAVersao()
    {
        CenarioDoParecerDeTeste cenario = CenarioDoParecerDeTeste.ComTudoRecusado();

        Result<CadastroLiberado> resultado = await cenario.ConferirAsync(cenario.Pedido("\"outra\"", "lida"), Vazio(cenario));

        Codigos(resultado).Should().Equal(
            AtoDaBancaErrorCodes.ConfiguracaoMudou,
            AvaliacaoDaConvocacaoErrorCodes.ResultadoPublicado,
            AvaliacaoDaConvocacaoErrorCodes.EnvioEmAndamento,
            AvaliacaoDaConvocacaoErrorCodes.NaoAtribuidaAVoce,
            AvaliacaoDaConvocacaoErrorCodes.SemEnvio,
            InscricaoErrorCodes.InscricaoCancelada);
    }

    [Fact]
    public async Task Conferir_InscricaoCancelada_RecusaComoAsDemaisOperacoesSemConferirAVersao()
    {
        CenarioDoParecerDeTeste cenario = new();
        cenario.CancelarAInscricao();

        Result<CadastroLiberado> resultado = await cenario.ConferirAsync(cenario.Pedido("\"outra\"", "lida"));

        Codigos(resultado).Should().Equal(InscricaoErrorCodes.InscricaoCancelada);
    }

    [Fact]
    public async Task Conferir_EnvioSemDocumentoDaBanca_AcusaAFaltaDeDocumentoADecidir()
    {
        CenarioDoParecerDeTeste cenario = CenarioDoParecerDeTeste.ComTudoRecusado();
        CadastroRelido semItem = cenario.Relido() with { Documentos = new(ItensDaAnaliseDeTeste.SemDocumento(), cenario.ComprovantesLidos, null, EnviouNestaConvocacao: true) };

        Codigos(await cenario.ConferirAsync(relido: semItem)).Should().Equal(
            AtoDaBancaErrorCodes.ConfiguracaoMudou,
            AvaliacaoDaConvocacaoErrorCodes.ResultadoPublicado,
            AvaliacaoDaConvocacaoErrorCodes.EnvioEmAndamento,
            AvaliacaoDaConvocacaoErrorCodes.NaoAtribuidaAVoce,
            AvaliacaoDaConvocacaoErrorCodes.SemItemADecidir,
            InscricaoErrorCodes.InscricaoCancelada);
    }

    [Fact]
    public async Task Conferir_EnvioAindaAberto_RecusaComADataSemConferirAVersao()
    {
        CenarioDoParecerDeTeste cenario = new();
        cenario.EncerrarOEnvioEm(CenarioDoParecerDeTeste.Instante.AddDays(2));

        Result<CadastroLiberado> resultado = await cenario.ConferirAsync(cenario.Pedido("\"outra\"", "lida"));

        Codigos(resultado).Should().Equal(AvaliacaoDaConvocacaoErrorCodes.EnvioEmAndamento);
        resultado.Errors[0].Error.Message.Should().Be(
            "A análise deste cadastro pode começar em 18/01/2026, depois do fim do período de envio dos documentos e formulários.");
    }

    [Fact]
    public async Task Conferir_DocumentoReenviado_RecusaPelaVersaoDoCadastroAntesDasMarcacoes()
    {
        CenarioDoParecerDeTeste cenario = new();
        CadastroRelido reenviado = cenario.Relido("gravada") with { Documentos = new(cenario.Itens, [Guid.CreateVersion7()], null, EnviouNestaConvocacao: true) };

        Codigos(await cenario.ConferirAsync(cenario.Pedido(versaoDasMarcacoes: "lida"), reenviado))
            .Should().Equal(AvaliacaoDaConvocacaoErrorCodes.PrecondicaoFalhou);
    }

    [Fact]
    public async Task Conferir_EnvioQueChegouDepoisDaLeituraDosDocumentos_RecusaPelaVersaoDoCadastro()
    {
        CenarioDoParecerDeTeste cenario = new();
        CadastroRelido relido = cenario.Relido() with
        {
            Documentos = new(cenario.Itens, cenario.ComprovantesLidos, null, EnviouNestaConvocacao: true, EnvioDepoisDaLeitura: true),
        };

        Codigos(await cenario.ConferirAsync(relido: relido)).Should().Equal(AvaliacaoDaConvocacaoErrorCodes.PrecondicaoFalhou);
    }

    [Theory]
    [InlineData(null, "gravada")]
    [InlineData("lida", "gravada")]
    [InlineData("lida", null)]
    public async Task Conferir_MarcacoesSalvasQueMudaram_Recusa(string? lida, string? gravada)
    {
        CenarioDoParecerDeTeste cenario = new();

        Codigos(await cenario.ConferirAsync(cenario.Pedido(versaoDasMarcacoes: lida), cenario.Relido(gravada)))
            .Should().Equal(ConferenciaDaBancaErrorCodes.AlteradaEmOutraAba);
    }

    [Fact]
    public async Task Conferir_SoDocumentoAproveitadoDeEnvioAnterior_RecusaComoSemEnvio()
    {
        CenarioDoParecerDeTeste cenario = new();
        CadastroRelido semEnvio = cenario.Relido() with { Documentos = new(cenario.Itens, cenario.ComprovantesLidos, null, EnviouNestaConvocacao: false) };

        Codigos(await cenario.ConferirAsync(relido: semEnvio)).Should().Equal(AvaliacaoDaConvocacaoErrorCodes.SemEnvio);
    }

    [Fact]
    public async Task Gravar_PrimeiroParecer_ConcluiOCadastroESalva()
    {
        CenarioDoParecerDeTeste cenario = new();
        ParecerPreparado preparado = (await cenario.PrepararAsync()).Value!;

        Result<ParecerDaBanca> resultado = await cenario.GravarAsync(preparado);

        resultado.Value!.Numero.Should().Be(1);
        cenario.Avaliacao.ParecerVigenteId.Should().Be(resultado.Value!.Id);
        cenario.Avaliacoes.Received(1).AdicionarParecer(resultado.Value!);
        await cenario.Unidade.Received(1).SalvarAlteracoesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Gravar_ConteudoIgualAoDoParecerVigente_RecusaComoRepetidoSemSalvar()
    {
        CenarioDoParecerDeTeste cenario = await CenarioDoParecerDeTeste.ComParecerAsync();
        ParecerPreparado repetido = (await cenario.PrepararAsync()).Value!;

        Codigos(await cenario.GravarAsync(repetido)).Should().Equal(ParecerDaBancaErrorCodes.Repetido);

        await cenario.Unidade.DidNotReceive().SalvarAlteracoesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Gravar_TextoAlterado_SubstituiOParecerVigente()
    {
        CenarioDoParecerDeTeste cenario = await CenarioDoParecerDeTeste.ComParecerAsync();
        ParecerPreparado alterado = (await cenario.PrepararAsync(cenario.Aceite("Outro texto."))).Value!;

        (await cenario.GravarAsync(alterado)).Value!.Numero.Should().Be(2);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("ux_pareceres_da_banca_avaliacao_numero")]
    [InlineData("ux_pareceres_da_banca_substituido")]
    public async Task Gravar_AlteracaoAoMesmoTempo_RecusaPelaVersaoEDescartaONaoSalvo(string? restricao)
    {
        CenarioDoParecerDeTeste cenario = new();
        ParecerPreparado preparado = (await cenario.PrepararAsync()).Value!;
        cenario.Unidade.SalvarAlteracoesAsync(Arg.Any<CancellationToken>()).ThrowsAsync(restricao is null
            ? new DbUpdateConcurrencyException()
            : new DbUpdateException("erro", new PostgresException("erro", "ERROR", "ERROR", "23505", constraintName: restricao)));

        Codigos(await cenario.GravarAsync(preparado)).Should().Equal(AvaliacaoDaConvocacaoErrorCodes.PrecondicaoFalhou);

        cenario.Unidade.Received(1).DescartarAlteracoesNaoSalvas();
    }

    [Fact]
    public void Resposta_DoParecerRegistrado_SerializaSemAVersaoNoCorpo()
    {
        ParecerRegistradoDto registrado = new(Guid.CreateVersion7(), Guid.CreateVersion7(), 1, CenarioDoParecerDeTeste.Instante, "CONCLUIDA", "\"versao\"");

        JsonSerializer.Serialize(registrado, JsonSerializerOptions.Web).Should().Contain("\"numero\":1").And.NotContain("versao").And.NotContain("eTag");
    }

    [Fact]
    public async Task Preparar_ConteudoRecusado_NaoCifra()
    {
        CenarioDoParecerDeTeste cenario = new();

        (await cenario.PrepararAsync(cenario.Aceite() with { Itens = [] })).IsFailure.Should().BeTrue();

        await cenario.Cifrador.DidNotReceive().CifrarAsync(Arg.Any<ParecerEmClaro>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Preparar_CadastroDeOutraPessoa_NaoDecifraOParecerQueVale()
    {
        CenarioDoParecerDeTeste cenario = await CenarioDoParecerDeTeste.ComParecerAsync();

        await cenario.PrepararAsync(lido: cenario.Lido() with { DesignacaoId = Guid.CreateVersion7() });

        await cenario.Cifrador.DidNotReceive().DecifrarAsync(Arg.Any<ParecerDaBanca>(), Arg.Any<CancellationToken>());
    }

    private static CadastroRelido Vazio(CenarioDoParecerDeTeste cenario) =>
        cenario.Relido("gravada") with { Documentos = new(ItensDaAnaliseDeTeste.SemDocumento(), [], null, EnviouNestaConvocacao: false) };

    private static IEnumerable<string> Codigos<T>(Result<T> resultado) => resultado.Errors.Select(static recusa => recusa.Error.Code);
}
