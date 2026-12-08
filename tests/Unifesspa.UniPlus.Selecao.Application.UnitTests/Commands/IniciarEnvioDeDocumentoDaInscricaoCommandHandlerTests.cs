namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands;

using AwesomeAssertions;

using Microsoft.EntityFrameworkCore;

using NSubstitute;
using NSubstitute.ExceptionExtensions;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.DTOs;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Testes.Compartilhado;

/// <summary>
/// O início do envio de documento da inscrição: a exigência na configuração congelada da versão da inscrição,
/// a pessoa, a apresentação e a disputa da revisão da inscrição.
/// </summary>
public sealed class IniciarEnvioDeDocumentoDaInscricaoCommandHandlerTests
{
    private readonly CenarioDosDocumentosDaInscricaoDeTeste _cenario = new();

    [Fact(DisplayName = "Iniciar o envio de uma exigência da versão da inscrição cria a apresentação e o arquivo pendente e devolve a URL")]
    public async Task Iniciar_ExigenciaDaVersao_CriaApresentacaoEArquivo()
    {
        _cenario.Rascunho();

        Result<IniciarEnvioDeDocumentoDaInscricaoDto> resultado = await _cenario.Iniciar(_cenario.Laudo);

        resultado.IsSuccess.Should().BeTrue();
        resultado.Value!.ContentTypeExigido.Should().Be("application/pdf");
        await _cenario.Documentos.Received(1).AdicionarApresentacaoAsync(Arg.Any<ApresentacaoDeDocumento>(), Arg.Any<CancellationToken>());
        await _cenario.Documentos.Received(1).AdicionarArquivoAsync(
            Arg.Is<ArquivoDaApresentacao>(a => a.Id == resultado.Value.ArquivoId && a.ObjectKey.Contains(a.Id.ToString("D"), StringComparison.Ordinal)),
            Arg.Any<CancellationToken>());
        await _cenario.UnidadeDeTrabalho.Received(1).SalvarAlteracoesAsync(Arg.Any<CancellationToken>());
    }

    [Fact(DisplayName = "O início avança e grava a revisão junto do arquivo")]
    public async Task Iniciar_EnvioPendente_GravaRevisao()
    {
        Inscricao inscricao = _cenario.Rascunho();
        int revisaoLida = inscricao.Revisao;

        (await _cenario.Iniciar(_cenario.Laudo)).IsSuccess.Should().BeTrue();

        inscricao.Revisao.Should().Be(revisaoLida + 1);
        await _cenario.Inscricoes.Received(1).AtualizarAsync(inscricao, Arg.Any<CancellationToken>());
        await _cenario.UnidadeDeTrabalho.Received(1).SalvarAlteracoesAsync(Arg.Any<CancellationToken>());
    }

    [Fact(DisplayName = "O rascunho que adota a versão divulgada tem a adoção gravada junto do envio pendente")]
    public async Task Iniciar_AdocaoDeVersao_EGravada()
    {
        Inscricao inscricao = _cenario.Rascunho();
        int revisaoLida = inscricao.Revisao;
        VersaoConfiguracao divulgada = DivulgarNovaVersao();

        (await _cenario.Iniciar(_cenario.Laudo)).IsSuccess.Should().BeTrue();

        inscricao.Formulario.VersaoFormularioId.Should().Be(divulgada.Id);
        inscricao.Revisao.Should().Be(revisaoLida + 2);
        await _cenario.Inscricoes.Received(1).AtualizarAsync(inscricao, Arg.Any<CancellationToken>());
        await _cenario.UnidadeDeTrabalho.Received(1).SalvarAlteracoesAsync(Arg.Any<CancellationToken>());
    }

    [Fact(DisplayName = "Conflito de revisão na gravação descarta as alterações e devolve inscrição alterada")]
    public async Task Iniciar_ConcorrenciaNaGravacao_DescartaAlteracoes()
    {
        Inscricao inscricao = _cenario.Rascunho();
        DivulgarNovaVersao();
        _cenario.UnidadeDeTrabalho.SalvarAlteracoesAsync(Arg.Any<CancellationToken>())
            .ThrowsAsync(new DbUpdateConcurrencyException("conflito sintético"));

        (await _cenario.Iniciar(_cenario.Laudo)).Error!.Code.Should().Be(DocumentoDaInscricaoErrorCodes.InscricaoAlterada);

        await _cenario.Inscricoes.Received(1).AtualizarAsync(inscricao, Arg.Any<CancellationToken>());
        await _cenario.Documentos.Received(1).AdicionarArquivoAsync(Arg.Any<ArquivoDaApresentacao>(), Arg.Any<CancellationToken>());
        _cenario.UnidadeDeTrabalho.Received(1).DescartarAlteracoesNaoSalvas();
    }

    private VersaoConfiguracao DivulgarNovaVersao()
    {
        VersaoConfiguracao divulgada = DivulgacaoDeTeste.VersaoConforme(_cenario.ProcessoId).Versao;
        DivulgacaoDeTeste.ConfigurarFixadaEDivulgada(_cenario.Processos, _cenario.Codecs, _cenario.Configuracao,
            fixada: (_cenario.Versao, DivulgacaoDeTeste.FimDoPeriodo), divulgada: (divulgada, DivulgacaoDeTeste.FimDoPeriodo));
        return divulgada;
    }

    [Fact(DisplayName = "Falha no início descarta as alterações sem salvar")]
    public async Task Iniciar_FalhaNoInicio_DescartaSemSalvar()
    {
        _cenario.Rascunho();

        Result<IniciarEnvioDeDocumentoDaInscricaoDto> resultado = await _cenario.Iniciar(CenarioDosDocumentosDaInscricaoDeTeste.Exigencia("OUTRA"));

        resultado.IsFailure.Should().BeTrue();
        _cenario.UnidadeDeTrabalho.Received(1).DescartarAlteracoesNaoSalvas();
        await _cenario.UnidadeDeTrabalho.DidNotReceive().SalvarAlteracoesAsync(Arg.Any<CancellationToken>());
        await _cenario.Inscricoes.DidNotReceiveWithAnyArgs().AtualizarAsync(default!, default);
    }

    [Fact(DisplayName = "Exigência ausente da configuração congelada da inscrição não recebe arquivo")]
    public async Task Iniciar_ExigenciaForaDaVersao_Recusa()
    {
        _cenario.Rascunho();

        Result<IniciarEnvioDeDocumentoDaInscricaoDto> resultado = await _cenario.Iniciar(CenarioDosDocumentosDaInscricaoDeTeste.Exigencia("OUTRA"));

        resultado.Error!.Code.Should().Be(DocumentoDaInscricaoErrorCodes.ExigenciaNaoEncontrada);
        await _cenario.Documentos.DidNotReceive().AdicionarArquivoAsync(Arg.Any<ArquivoDaApresentacao>(), Arg.Any<CancellationToken>());
    }

    [Fact(DisplayName = "Exigência de outra fase que não a da inscrição não recebe arquivo")]
    public async Task Iniciar_ExigenciaDeOutraFase_Recusa()
    {
        _cenario.Rascunho();

        Result<IniciarEnvioDeDocumentoDaInscricaoDto> resultado = await _cenario.Iniciar(_cenario.DeOutraFase);

        resultado.Error!.Code.Should().Be(DocumentoDaInscricaoErrorCodes.ExigenciaNaoEncontrada);
        await _cenario.Documentos.DidNotReceive().AdicionarArquivoAsync(Arg.Any<ArquivoDaApresentacao>(), Arg.Any<CancellationToken>());
    }

    [Theory(DisplayName = "A exigência por ocorrência pede uma ocorrência que a inscrição tem; a que não se repete não admite ocorrência")]
    [InlineData("LAUDO", "dep-1", false)]
    [InlineData("CERTIDAO", null, false)]
    [InlineData("CERTIDAO", "dep-9", false)]
    [InlineData("CERTIDAO", "dep-1", true)]
    public async Task Iniciar_Ocorrencia_ConfereComAExigencia(string exigencia, string? ocorrencia, bool aceita)
    {
        _cenario.Rascunho("dep-1", "dep-2");

        Result<IniciarEnvioDeDocumentoDaInscricaoDto> resultado = await _cenario.Iniciar(exigencia == "LAUDO" ? _cenario.Laudo : _cenario.Certidao, ocorrencia);

        resultado.IsSuccess.Should().Be(aceita);
        if (!aceita)
        {
            resultado.Error!.Code.Should().Be(DocumentoDaInscricaoErrorCodes.OcorrenciaInvalida);
        }
    }

    [Fact(DisplayName = "A apresentação informada deve ser da mesma exigência e inscrição")]
    public async Task Iniciar_ApresentacaoInformada_ConfereExigenciaEInscricao()
    {
        Inscricao inscricao = _cenario.Rascunho("dep-1");
        ApresentacaoDeDocumento doLaudo = ApresentacaoDeDocumento.Criar(inscricao.Id, Guid.NewGuid(), _cenario.Laudo, null, null).Value!;
        _cenario.Documentos.ObterApresentacaoAsync(doLaudo.Id, Arg.Any<CancellationToken>()).Returns(doLaudo);

        (await _cenario.Iniciar(_cenario.Certidao, "dep-1", doLaudo.Id)).Error!.Code.Should().Be(DocumentoDaInscricaoErrorCodes.ApresentacaoNaoEncontrada);

        Result<IniciarEnvioDeDocumentoDaInscricaoDto> verso = await _cenario.Iniciar(_cenario.Laudo, apresentacaoId: doLaudo.Id);
        verso.Value!.ApresentacaoId.Should().Be(doLaudo.Id);
        await _cenario.Documentos.DidNotReceive().AdicionarApresentacaoAsync(Arg.Any<ApresentacaoDeDocumento>(), Arg.Any<CancellationToken>());
    }

    [Fact(DisplayName = "Com as inscrições encerradas o envio é recusado")]
    public async Task Iniciar_ForaDoPeriodo_Recusa()
    {
        _cenario.Rascunho();

        Result<IniciarEnvioDeDocumentoDaInscricaoDto> resultado = await _cenario.Iniciar(_cenario.Laudo, agora: DivulgacaoDeTeste.DentroDoPeriodo.AddMonths(1));

        resultado.Error!.Code.Should().Be(InscricaoErrorCodes.ForaDoPeriodo);
    }

    [Theory(DisplayName = "Exigência ou tamanho ausentes são recusados como campos obrigatórios, juntos, e a inscrição não é alterada")]
    [InlineData(false, true, "exigenciaId")]
    [InlineData(true, false, "tamanhoBytes")]
    [InlineData(false, false, "exigenciaId", "tamanhoBytes")]
    public async Task Iniciar_CamposAusentes_RecusaComoObrigatoriosSemAlterarAInscricao(bool comExigencia, bool comTamanho, params string[] ausentes)
    {
        _cenario.Rascunho();

        Result<IniciarEnvioDeDocumentoDaInscricaoDto> resultado = await _cenario.IniciarComCamposDoPedido(
            comExigencia ? _cenario.Laudo.Id : null, comTamanho ? 2048 : null);

        resultado.Errors.Select(static e => e.Field).Should().Equal(ausentes);
        resultado.Errors.Should().OnlyContain(static e => e.Error.Code == CodigosDeValidacao.Obrigatorio);
        await _cenario.Inscricoes.DidNotReceiveWithAnyArgs().AtualizarAsync(default!, default);
        await _cenario.Inscricoes.DidNotReceiveWithAnyArgs().AtualizarAsync(default!, default);
        await _cenario.Documentos.DidNotReceive().AdicionarArquivoAsync(Arg.Any<ArquivoDaApresentacao>(), Arg.Any<CancellationToken>());
        await _cenario.UnidadeDeTrabalho.DidNotReceive().SalvarAlteracoesAsync(Arg.Any<CancellationToken>());
    }

    [Fact(DisplayName = "Tamanho zero informado continua recusado como arquivo vazio, e exigência informada que não existe, como inexistente")]
    public async Task Iniciar_TamanhoZeroEExigenciaInexistente_ContinuamComOMotivoProprio()
    {
        _cenario.Rascunho();

        Result<IniciarEnvioDeDocumentoDaInscricaoDto> vazio = await _cenario.IniciarComCamposDoPedido(_cenario.Laudo.Id, 0);
        Result<IniciarEnvioDeDocumentoDaInscricaoDto> inexistente = await _cenario.IniciarComCamposDoPedido(Guid.CreateVersion7(), 2048);

        vazio.Errors.Should().ContainSingle().Which.Field.Should().Be("tamanhoBytes");
        vazio.Errors[0].Error.Code.Should().Be(DocumentoDaInscricaoErrorCodes.ArquivoVazio);
        inexistente.Error!.Code.Should().Be(DocumentoDaInscricaoErrorCodes.ExigenciaNaoEncontrada);
    }

    [Fact(DisplayName = "Tamanho ausente e tipo de mídia que a exigência não aceita saem juntos, e a inscrição não é alterada")]
    public async Task Iniciar_TamanhoAusenteEFormatoRecusado_RecusaOsDoisSemAlterarAInscricao()
    {
        _cenario.Rascunho();

        Result<IniciarEnvioDeDocumentoDaInscricaoDto> resultado = await _cenario.IniciarComCamposDoPedido(_cenario.Laudo.Id, null, "image/png");

        resultado.Errors.Select(static e => (e.Field, e.Error.Code)).Should().Equal(
            ("tamanhoBytes", CodigosDeValidacao.Obrigatorio),
            ("tipoDeMidia", DocumentoDaInscricaoErrorCodes.FormatoNaoAceitoPelaExigencia));
        await _cenario.Inscricoes.DidNotReceiveWithAnyArgs().AtualizarAsync(default!, default);
        await _cenario.Inscricoes.DidNotReceiveWithAnyArgs().AtualizarAsync(default!, default);
        await _cenario.UnidadeDeTrabalho.DidNotReceive().SalvarAlteracoesAsync(Arg.Any<CancellationToken>());
    }

    [Fact(DisplayName = "Exigência e tamanho ausentes com tipo de mídia inválido saem só com as duas ausências, pois o formato depende da exigência")]
    public async Task Iniciar_ExigenciaETamanhoAusentes_NaoAvaliaOFormato()
    {
        _cenario.Rascunho();

        Result<IniciarEnvioDeDocumentoDaInscricaoDto> resultado = await _cenario.IniciarComCamposDoPedido(null, null, "image/png");

        resultado.Errors.Select(static e => e.Field).Should().Equal("exigenciaId", "tamanhoBytes");
    }

    [Fact(DisplayName = "Exigência ausente com tamanho zero saem juntas, a ausência e o arquivo vazio, e a inscrição não é alterada")]
    public async Task Iniciar_ExigenciaAusenteETamanhoZero_RecusaAsDuasSemAlterarAInscricao()
    {
        _cenario.Rascunho();

        Result<IniciarEnvioDeDocumentoDaInscricaoDto> resultado = await _cenario.IniciarComCamposDoPedido(null, 0);

        resultado.Errors.Select(static e => (e.Field, e.Error.Code)).Should().Equal(
            ("exigenciaId", CodigosDeValidacao.Obrigatorio),
            ("tamanhoBytes", DocumentoDaInscricaoErrorCodes.ArquivoVazio));
        await ConferirInscricaoIntactaAsync();
    }

    [Fact(DisplayName = "Exigência ausente com tipo de mídia que a API nunca aceita saem juntas, e a inscrição não é alterada")]
    public async Task Iniciar_ExigenciaAusenteEMidiaInaceitavel_RecusaAsDuasSemAlterarAInscricao()
    {
        _cenario.Rascunho();

        Result<IniciarEnvioDeDocumentoDaInscricaoDto> resultado = await _cenario.IniciarComCamposDoPedido(null, 2048, "text/plain");

        resultado.Errors.Select(static e => (e.Field, e.Error.Code)).Should().Equal(
            ("exigenciaId", CodigosDeValidacao.Obrigatorio),
            ("tipoDeMidia", DocumentoDaInscricaoErrorCodes.FormatoNaoAceitoPelaExigencia));
        await ConferirInscricaoIntactaAsync();
    }

    [Fact(DisplayName = "Exigência informada que não existe e tamanho ausente saem juntos, e a inscrição não é alterada")]
    public async Task Iniciar_ExigenciaInexistenteETamanhoAusente_RecusaOsDoisSemAlterarAInscricao()
    {
        _cenario.Rascunho();

        Result<IniciarEnvioDeDocumentoDaInscricaoDto> resultado = await _cenario.IniciarComCamposDoPedido(Guid.CreateVersion7(), null);

        resultado.Errors.Select(static e => (e.Field, e.Error.Code)).Should().Equal(
            ("tamanhoBytes", CodigosDeValidacao.Obrigatorio),
            ("exigenciaId", DocumentoDaInscricaoErrorCodes.ExigenciaNaoEncontrada));
        await ConferirInscricaoIntactaAsync();
    }

    [Fact(DisplayName = "Tamanho ausente e ocorrência informada para exigência que não se repete saem juntos, e a inscrição não é alterada")]
    public async Task Iniciar_TamanhoAusenteEOcorrenciaInvalida_RecusaOsDoisSemAlterarAInscricao()
    {
        _cenario.Rascunho();

        Result<IniciarEnvioDeDocumentoDaInscricaoDto> resultado = await _cenario.IniciarComCamposDoPedido(_cenario.Laudo.Id, null, ocorrenciaId: "ocorrencia-que-nao-existe");

        resultado.Errors.Select(static e => (e.Field, e.Error.Code)).Should().Equal(
            ("tamanhoBytes", CodigosDeValidacao.Obrigatorio),
            ("ocorrenciaId", DocumentoDaInscricaoErrorCodes.OcorrenciaInvalida));
        await ConferirInscricaoIntactaAsync();
    }

    [Fact(DisplayName = "Pedido com pessoa ausente, apresentação de outra exigência, formato e tamanho inválidos recusa as quatro causas")]
    public async Task Iniciar_PedidoComQuatroCausas_RecusaNaOrdem()
    {
        Inscricao inscricao = _cenario.Rascunho();
        ApresentacaoDeDocumento outra = ApresentacaoDeDocumento.Criar(inscricao.Id, Guid.NewGuid(), _cenario.Laudo, null, null).Value!;
        _cenario.Documentos.ObterApresentacaoAsync(outra.Id, Arg.Any<CancellationToken>()).Returns(outra);
        Result<IniciarEnvioDeDocumentoDaInscricaoDto> resultado = await _cenario.IniciarComCamposDoPedido(
            _cenario.Certidao.Id, Unifesspa.UniPlus.ArquivosEnviados.LimiteDoTamanhoDoArquivo.TetoAbsolutoBytes + 1, "image/png", "pessoa-ausente", outra.Id);

        resultado.Errors.Select(static e => (e.Field, e.Error.Code)).Should().Equal(
            ("ocorrenciaId", DocumentoDaInscricaoErrorCodes.OcorrenciaInvalida),
            ("apresentacaoId", DocumentoDaInscricaoErrorCodes.ApresentacaoNaoEncontrada),
            ("tipoDeMidia", DocumentoDaInscricaoErrorCodes.FormatoNaoAceitoPelaExigencia),
            ("tamanhoBytes", DocumentoDaInscricaoErrorCodes.TamanhoExcedido));
    }

    [Fact(DisplayName = "Pedido completo com exigência inexistente, tipo de mídia que a API nunca aceita e tamanho acima do teto recusa os três juntos")]
    public async Task Iniciar_PedidoCompletoComExigenciaInexistente_SomaMidiaETamanho()
    {
        _cenario.Rascunho();

        Result<IniciarEnvioDeDocumentoDaInscricaoDto> resultado = await _cenario.IniciarComCamposDoPedido(Guid.CreateVersion7(), Unifesspa.UniPlus.ArquivosEnviados.LimiteDoTamanhoDoArquivo.TetoAbsolutoBytes + 1, "text/plain", "pessoa-ausente", Guid.NewGuid());

        resultado.Errors.Select(static e => (e.Field, e.Error.Code)).Should().Equal(
            ("exigenciaId", DocumentoDaInscricaoErrorCodes.ExigenciaNaoEncontrada),
            ("tipoDeMidia", DocumentoDaInscricaoErrorCodes.FormatoNaoAceitoPelaExigencia),
            ("tamanhoBytes", DocumentoDaInscricaoErrorCodes.TamanhoExcedido));
    }

    [Fact(DisplayName = "Tamanho ausente e apresentação que não existe saem juntos, e a inscrição não é alterada")]
    public async Task Iniciar_TamanhoAusenteEApresentacaoInexistente_RecusaOsDoisSemAlterarAInscricao()
    {
        _cenario.Rascunho();

        Result<IniciarEnvioDeDocumentoDaInscricaoDto> resultado = await _cenario.IniciarComCamposDoPedido(_cenario.Laudo.Id, null, apresentacaoId: Guid.CreateVersion7());

        resultado.Errors.Select(static e => (e.Field, e.Error.Code)).Should().Equal(
            ("tamanhoBytes", CodigosDeValidacao.Obrigatorio),
            ("apresentacaoId", DocumentoDaInscricaoErrorCodes.ApresentacaoNaoEncontrada));
        await ConferirInscricaoIntactaAsync();
    }

    [Fact(DisplayName = "Exigência ausente com tamanho acima do teto absoluto de 20 MB saem juntas, e a inscrição não é alterada")]
    public async Task Iniciar_ExigenciaAusenteETamanhoAcimaDoTeto_RecusaAsDuasSemAlterarAInscricao()
    {
        _cenario.Rascunho();

        Result<IniciarEnvioDeDocumentoDaInscricaoDto> resultado = await _cenario.IniciarComCamposDoPedido(null, Unifesspa.UniPlus.ArquivosEnviados.LimiteDoTamanhoDoArquivo.TetoAbsolutoBytes + 1);

        resultado.Errors.Select(static e => (e.Field, e.Error.Code)).Should().Equal(
            ("exigenciaId", CodigosDeValidacao.Obrigatorio),
            ("tamanhoBytes", DocumentoDaInscricaoErrorCodes.TamanhoExcedido));
        await ConferirInscricaoIntactaAsync();
    }

    [Fact(DisplayName = "Formato que a exigência não aceita recusa só o formato: o tamanho não é conferido contra um limite que o formato recusado não tem")]
    public async Task Iniciar_FormatoRecusadoETamanhoGrande_RecusaSoOFormato()
    {
        _cenario.Rascunho();

        Result<IniciarEnvioDeDocumentoDaInscricaoDto> resultado = await _cenario.IniciarComCamposDoPedido(_cenario.Laudo.Id, 15L * 1024 * 1024, "image/png");

        resultado.Errors.Select(static e => (e.Field, e.Error.Code)).Should().Equal(
            ("tipoDeMidia", DocumentoDaInscricaoErrorCodes.FormatoNaoAceitoPelaExigencia));
    }

    [Fact(DisplayName = "Formato recusado com tamanho acima do teto do sistema recusa o formato e o teto, sem citar limite da exigência")]
    public async Task Iniciar_FormatoRecusadoETamanhoAcimaDoTeto_RecusaFormatoETeto()
    {
        _cenario.Rascunho();

        Result<IniciarEnvioDeDocumentoDaInscricaoDto> resultado = await _cenario.IniciarComCamposDoPedido(
            _cenario.Laudo.Id, Unifesspa.UniPlus.ArquivosEnviados.LimiteDoTamanhoDoArquivo.TetoAbsolutoBytes + 1, "image/png");

        resultado.Errors.Select(static e => (e.Field, e.Error.Code)).Should().Equal(
            ("tipoDeMidia", DocumentoDaInscricaoErrorCodes.FormatoNaoAceitoPelaExigencia),
            ("tamanhoBytes", DocumentoDaInscricaoErrorCodes.TamanhoExcedido));
        resultado.Errors[1].Error.Message.Should().Contain("20 MB").And.NotContain("exigência");
    }

    private async Task ConferirInscricaoIntactaAsync()
    {
        await _cenario.Inscricoes.DidNotReceiveWithAnyArgs().AtualizarAsync(default!, default);
        await _cenario.Inscricoes.DidNotReceiveWithAnyArgs().AtualizarAsync(default!, default);
        await _cenario.Documentos.DidNotReceive().AdicionarArquivoAsync(Arg.Any<ArquivoDaApresentacao>(), Arg.Any<CancellationToken>());
        await _cenario.UnidadeDeTrabalho.DidNotReceive().SalvarAlteracoesAsync(Arg.Any<CancellationToken>());
    }
}
