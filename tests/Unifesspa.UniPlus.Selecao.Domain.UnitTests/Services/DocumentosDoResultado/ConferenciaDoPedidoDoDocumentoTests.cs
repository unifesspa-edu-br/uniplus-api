namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.Services.DocumentosDoResultado;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Application.Services.AcessoPelaBanca;
using Unifesspa.UniPlus.Selecao.Application.Services.DocumentosDoResultado;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Assinantes;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.ClassificacaoDasInscricoes;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.DocumentosDoResultado;
using Unifesspa.UniPlus.Selecao.Domain.UnitTests.Entities;
using Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.DocumentosDoResultado;

using static Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.ClassificacaoDasInscricoes.PessoasDeTeste;

public sealed class ConferenciaDoPedidoDoDocumentoTests
{
    private readonly CenarioDoDocumentoDaClassificacao _cenario = new();

    [Fact(DisplayName = "Sem recusa, o pedido sai com o cálculo, a versão, a fase e o resumo dos dados")]
    public async Task Conferir_CalculoEmOrdem_DevolveOPedido()
    {
        PedidoConferido pedido = await _cenario.ConferidoAsync();

        (pedido.ProcessoId, pedido.VersaoConfiguracaoId, pedido.Fase.FaseId, pedido.Item).Should().Be(
            (_cenario.Calculo.ProcessoSeletivoId, _cenario.Versao.Id, _cenario.FaseId, _cenario.Item));
        pedido.Origem.Should().Be(new CalculoDeOrigem(_cenario.Calculo.Id));
        pedido.ResumoSemAssinantes.Should().HaveLength(64);
    }

    [Fact(DisplayName = "Com a versão vigente diferente da que autorizou o pedido, a recusa é só essa e o cálculo não é lido")]
    public async Task Conferir_ConfiguracaoMudou_NaoLeMaisNada()
    {
        Result<PedidoConferido> resposta = await _cenario.ConferirAsync(Guid.CreateVersion7());

        resposta.Errors.Select(static erro => erro.Error).Should().Equal(AtoAutorizadoDaBanca.ConfiguracaoMudou);
        await _cenario.Publicacao.Ultimos.DidNotReceiveWithAnyArgs().LerAsync(default!, default);
        _cenario.Assinantes.Leituras.Should().Be(0);
    }

    [Fact(DisplayName = "Com o resultado já publicado no ciclo, a recusa é só essa e as inscrições não são lidas")]
    public async Task Conferir_ResultadoPublicado_NaoLeAsInscricoes()
    {
        _cenario.ComResultadoPublicado();
        _cenario.SemPareceres();

        Result<PedidoConferido> resposta = await _cenario.ConferirAsync();

        Codigos(resposta).Should().Equal(PublicacaoDoResultadoErrorCodes.ResultadoJaPublicado);
        await _cenario.Calculos.DidNotReceiveWithAnyArgs().LerAsync(default, default, default);
        _cenario.Assinantes.Leituras.Should().Be(0);
    }

    // O cálculo tem de ser grande para os dois anexos passarem do máximo de arquivos de um ato.
    [Fact(DisplayName = "Falta de parecer, arquivos demais e falta de assinantes saem juntos, nessa ordem e só com quantidades")]
    public async Task Conferir_TodasAsRecusasDoCalculoConcluido_SaemJuntas()
    {
        CalcularSemPareceres(32_000);
        _cenario.SemListaDeAssinantes();

        Result<PedidoConferido> resposta = await _cenario.ConferirAsync();

        Codigos(resposta).Should().Equal(
            PublicacaoDoResultadoErrorCodes.InscricoesSemParecer,
            PublicacaoDoResultadoErrorCodes.DocumentoComAnexosDemais,
            AssinantesErrorCodes.EmissaoSemAssinantes);
        Mensagens(resposta).First().Should().Contain("Inscrições sem parecer sobre o cálculo atual: 32000.");
    }

    // Cada anexo conta os PDFs em que é dividido e a sua planilha.
    [Theory(DisplayName = "O máximo de anexos de um ato conta a planilha de cada anexo")]
    [InlineData(22_000, null)]
    [InlineData(22_001, "O documento teria 23 arquivos (13 do Anexo I e 10 do Anexo II), e um ato aceita no máximo 22 anexos. ")]
    public async Task Conferir_NoLimiteDeAnexos_ContaAsPlanilhas(int inscritas, string? recusa)
    {
        CalcularSemPareceres(inscritas);

        Result<PedidoConferido> resposta = await _cenario.ConferirAsync();

        string[] mensagens = [.. Mensagens(resposta).Skip(1)];
        if (recusa is null)
            mensagens.Should().BeEmpty();
        else
            mensagens.Should().ContainSingle().Which.Should().StartWith(recusa);
    }

    private void CalcularSemPareceres(int inscritas)
    {
        _cenario.Calculando(DocumentoDeTeste.Vagas(1, new("AC", 1), new("LI_EP", 1)), [.. Enumerable.Range(1000, inscritas)
            .Select(static numero => Pessoa(numero, ComNota(700m)).Concorrendo("AC LI_EP").Escolhendo(DocumentoDeTeste.CursoA))]);
        _cenario.SemPareceres();
    }

    [Fact(DisplayName = "O cálculo parado num empate é recusado junto com a falta de assinantes")]
    public async Task Conferir_CalculoInterrompido_NaoLeOCalculoInteiro()
    {
        _cenario.ComUltimo(ApoioDoCalculoDaClassificacao.Registrar(ApoioDoCalculoDaClassificacao.Interrompida()));
        _cenario.SemListaDeAssinantes();

        Result<PedidoConferido> resposta = await _cenario.ConferirAsync();

        Codigos(resposta).Should().Equal(PublicacaoDoResultadoErrorCodes.CalculoNaoChegouAoFim, AssinantesErrorCodes.EmissaoSemAssinantes);
        await _cenario.Calculos.DidNotReceiveWithAnyArgs().LerAsync(default, default, default);
    }

    [Fact(DisplayName = "A desatualização do cálculo, a falta de parecer e a de assinantes saem juntas, sem ler o cálculo inteiro")]
    public async Task Conferir_CalculoDesatualizado_NaoLeOCalculoInteiro()
    {
        _cenario.Publicacao.ComUltimo(_cenario.Publicacao.Ultimo with { ResumoDasEntradas = new string('f', 64) });
        _cenario.SemPareceres();
        _cenario.SemListaDeAssinantes();

        Result<PedidoConferido> resposta = await _cenario.ConferirAsync();

        Codigos(resposta).Should().Equal(PublicacaoDoResultadoErrorCodes.CalculoDesatualizado,
            PublicacaoDoResultadoErrorCodes.InscricoesSemParecer, AssinantesErrorCodes.EmissaoSemAssinantes);
        await _cenario.Calculos.DidNotReceiveWithAnyArgs().LerAsync(default, default, default);
    }

    [Fact(DisplayName = "O resultado definitivo não exige o parecer, e quem foi eliminado sem ele sai com as causas do cálculo")]
    public async Task Conferir_DefinitivoSemParecer_DevolveOPedidoEMontaALista()
    {
        CenarioDoDocumentoDaClassificacao definitivo = new(PapelDaPublicacaoPrevista.Definitivo);
        definitivo.SemPareceres();

        Result<PedidoConferido> resposta = await definitivo.ConferirAsync();

        resposta.IsSuccess.Should().BeTrue();
    }

    [Fact(DisplayName = "Sem cálculo registrado, a recusa sai junto com a falta de assinantes")]
    public async Task Conferir_SemCalculo_Recusa()
    {
        _cenario.Publicacao.SemCalculo();
        _cenario.SemListaDeAssinantes();

        Codigos(await _cenario.ConferirAsync()).Should().Equal(
            PublicacaoDoResultadoErrorCodes.CalculoAusente, AssinantesErrorCodes.EmissaoSemAssinantes);
    }

    [Fact(DisplayName = "O item que não decide a classificação não tem documento, ainda que a publicação não exija cálculo dele")]
    public async Task Conferir_ItemSemClassificacao_Recusa()
    {
        _cenario.Publicacao.Fase = ProcessosSeletivos.ClassificacaoDasInscricoes.ProcessosDeTeste.FaseDoResultado(
            PapelDaPublicacaoPrevista.Preliminar, TipoMotivoDeDecisao.HomologacaoDasInscricoes);

        Result<PedidoConferido> resposta = await _cenario.ConferirAsync();

        Codigos(resposta).Should().StartWith(CalculoDaClassificacaoErrorCodes.ItemSemDecisaoDeClassificacao);
        await _cenario.Publicacao.Ultimos.DidNotReceiveWithAnyArgs().LerAsync(default!, default);
    }

    [Fact(DisplayName = "Depois das travas, o pedido sem mudança devolve quem assina")]
    public async Task Reconferir_SemMudanca_DevolveOsAssinantes()
    {
        Result<AssinantesDaEmissao> resposta = await ReconferirAsync(await _cenario.ConferidoAsync());

        resposta.Value!.Aptos.Select(static apto => apto.Nome).Should().Equal(
            CadastroDeAssinantesDeTeste.NomeDeBetina, CadastroDeAssinantesDeTeste.NomeDeBreno);
    }

    [Fact(DisplayName = "Depois das travas, a retificação publicada no meio recusa o pedido")]
    public async Task Reconferir_ConfiguracaoMudou_Recusa()
    {
        PedidoConferido pedido = await _cenario.ConferidoAsync();

        Result<AssinantesDaEmissao> resposta = await ReconferirAsync(pedido with { VersaoConfiguracaoId = Guid.CreateVersion7() });

        resposta.Error.Should().Be(AtoAutorizadoDaBanca.ConfiguracaoMudou);
    }

    [Fact(DisplayName = "Depois das travas, o resultado publicado no meio recusa o pedido")]
    public async Task Reconferir_Publicado_Recusa()
    {
        PedidoConferido pedido = await _cenario.ConferidoAsync();
        _cenario.ComResultadoPublicado();

        (await ReconferirAsync(pedido)).Error!.Code.Should().Be(PublicacaoDoResultadoErrorCodes.ResultadoJaPublicado);
    }

    [Fact(DisplayName = "Depois das travas, um cálculo registrado no meio pede que a operação seja repetida")]
    public async Task Reconferir_OutroCalculo_Recusa()
    {
        PedidoConferido pedido = await _cenario.ConferidoAsync();
        _cenario.Publicacao.ComUltimo(_cenario.Publicacao.Ultimo with { Id = Guid.CreateVersion7() });

        (await ReconferirAsync(pedido)).Error!.Code.Should().Be("uniplus.concorrencia.conflito");
    }

    private Task<Result<AssinantesDaEmissao>> ReconferirAsync(PedidoConferido pedido) =>
        _cenario.Conferencia().ReconferirAsync(pedido, CenarioDoCalculoNaPublicacao.Encerradas, CancellationToken.None);

    private static IEnumerable<string> Codigos(Result<PedidoConferido> resposta) => resposta.Errors.Select(static erro => erro.Error.Code);

    private static IEnumerable<string> Mensagens(Result<PedidoConferido> resposta) => resposta.Errors.Select(static erro => erro.Error.Message);
}
