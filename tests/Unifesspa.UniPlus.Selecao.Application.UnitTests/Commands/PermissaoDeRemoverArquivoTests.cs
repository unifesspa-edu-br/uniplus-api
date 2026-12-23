namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Application.Abstractions.ArquivosEnviados;
using Unifesspa.UniPlus.Application.Abstractions.Interfaces;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.Commands.DocumentosDaInscricao;
using Unifesspa.UniPlus.Selecao.Application.DTOs;
using Unifesspa.UniPlus.Selecao.Application.Services;
using Unifesspa.UniPlus.Selecao.Application.Services.Inscricoes;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

public sealed class PermissaoDeRemoverArquivoTests
{
    private readonly CenarioDosDocumentosDaInscricaoDeTeste _cenario = new();

    [Theory]
    [InlineData(0, true)]
    [InlineData(1, false)]
    public async Task FormularioEnviado_NoFimDoPrazo_LeituraRemocaoEEnvioConcordam(int ticksDepois, bool permitido)
    {
        DateTimeOffset fim = DivulgacaoDeTeste.DentroDoPeriodo;
        _cenario.RetificarPrazoDoFormulario(_cenario.Laudo.FormularioCodigo, fim);
        Inscricao inscricao = _cenario.ComFormularioEnviado();
        ArquivoDaApresentacao arquivo = PrepararArquivo(inscricao, fim);
        await ConferirLeituraEOperacoes(inscricao, arquivo, fim.AddTicks(ticksDepois), permitido,
            permitido ? null : FormularioProcessoErrorCodes.EnvioForaDoPrazo);
    }

    [Theory]
    [InlineData(0, true)]
    [InlineData(1, false)]
    public async Task Rascunho_NoFimDasInscricoes_LeituraRemocaoEEnvioConcordam(int ticksDepois, bool permitido)
    {
        DateTimeOffset fim = DivulgacaoDeTeste.FimDoPeriodo;
        _cenario.RetificarPrazoDoFormulario(_cenario.Laudo.FormularioCodigo, fim.AddDays(1));
        Inscricao inscricao = _cenario.Rascunho();
        ArquivoDaApresentacao arquivo = PrepararArquivo(inscricao, fim);
        await ConferirLeituraEOperacoes(inscricao, arquivo, fim.AddTicks(ticksDepois), permitido, null);
    }

    [Fact]
    public async Task Rascunho_ComInscricoesAbertasEPrazoEncerrado_RecusaEnvioERemocao()
    {
        DateTimeOffset agora = DivulgacaoDeTeste.DentroDoPeriodo;
        _cenario.RetificarPrazoDoFormulario(_cenario.Laudo.FormularioCodigo, agora.AddTicks(-1));
        Inscricao inscricao = _cenario.Rascunho();
        ArquivoDaApresentacao arquivo = PrepararArquivo(inscricao, agora);
        await ConferirLeituraEOperacoes(inscricao, arquivo, agora, false, FormularioProcessoErrorCodes.EnvioForaDoPrazo);
    }

    [Fact]
    public async Task DocumentoComTresArquivos_NoPrazo_PermiteRemoverCadaArquivo()
    {
        DateTimeOffset agora = DivulgacaoDeTeste.DentroDoPeriodo;
        Inscricao inscricao = _cenario.Rascunho();
        ArquivoDaApresentacao primeiro = PrepararArquivo(inscricao, agora);
        primeiro.ApresentacaoId.Should().NotBeNull();
        Guid apresentacaoId = primeiro.ApresentacaoId.GetValueOrDefault();
        ArquivoDaApresentacao segundo = NovoArquivo(inscricao, apresentacaoId, agora);
        ArquivoDaApresentacao terceiro = NovoArquivo(inscricao, apresentacaoId, agora);
        _cenario.Documentos.ListarArquivosDaInscricaoAsync(inscricao.Id, Arg.Any<CancellationToken>()).Returns([primeiro, segundo, terceiro]);
        DocumentoDaInscricaoDto documento = (await Documentos(inscricao, agora)).Single();
        documento.Arquivos.Should().HaveCount(3).And.OnlyContain(a => a.Acoes.PodeRemover);
    }

    [Fact]
    public async Task DocumentoObrigatorio_ComUltimoArquivo_RemocaoEPermitida()
    {
        DateTimeOffset agora = DivulgacaoDeTeste.DentroDoPeriodo;
        Inscricao inscricao = _cenario.Rascunho();
        DocumentoExigido exigencia = DocumentoExigidoDeTeste.Novo().NaFase(_cenario.Laudo.ExigidoNaFaseId).Criar().Value!;
        ApresentacaoDeDocumento apresentacao = ApresentacaoDeDocumento.Criar(inscricao.Id, Guid.NewGuid(), exigencia, null, null).Value!;
        RelogioFixo relogio = new(agora);
        ArquivoDaApresentacao arquivo = ArquivoDaApresentacao.IniciarPendente(DocumentoDoArquivo.DoPreenchimento(apresentacao.Id), inscricao.Id,
            exigencia, "application/pdf", 2048, relogio, PrazosDoArquivoEnviado.Envio).Value!;
        _cenario.Documentos.ObterArquivoAsync(arquivo.Id, Arg.Any<CancellationToken>()).Returns(arquivo);
        _cenario.Documentos.ListarApresentacoesDaInscricaoAsync(inscricao.Id, Arg.Any<CancellationToken>()).Returns([apresentacao]);
        _cenario.Documentos.ListarArquivosDaInscricaoAsync(inscricao.Id, Arg.Any<CancellationToken>()).Returns([arquivo]);
        _cenario.Documentos.ListarFormulariosDosPreenchimentosAsync(inscricao.Id, Arg.Any<CancellationToken>()).Returns(
            new Dictionary<Guid, string> { [apresentacao.PreenchimentoId] = exigencia.FormularioCodigo.Valor });
        (await Remover(arquivo, agora)).IsSuccess.Should().BeTrue();
    }

    [Fact]
    public async Task InscricaoCancelada_NaoPermiteRemoverNemEnviarArquivo()
    {
        DateTimeOffset agora = DivulgacaoDeTeste.DentroDoPeriodo;
        Inscricao inscricao = _cenario.ComFormularioEnviado();
        PrepararArquivo(inscricao, agora);
        inscricao.Cancelar(null, "titular", agora, PrecondicaoIfMatch.DeTags([inscricao.ETag])).IsSuccess.Should().BeTrue();
        DocumentoDaInscricaoDto documento = (await Documentos(inscricao, agora)).Single();
        documento.Acoes.PodeEnviarArquivo.Should().BeFalse();
        documento.Arquivos.Should().ContainSingle().Which.Acoes.PodeRemover.Should().BeFalse();
    }

    [Fact]
    public async Task ArquivoRetiradoNaCorrecao_SegundaRemocaoIndependeDoPrazo()
    {
        DateTimeOffset fim = DivulgacaoDeTeste.DentroDoPeriodo;
        _cenario.RetificarPrazoDoFormulario(_cenario.Laudo.FormularioCodigo, fim);
        Inscricao inscricao = _cenario.ComFormularioEnviado();
        ArquivoDaApresentacao arquivo = PrepararArquivo(inscricao, fim);
        CorrecoesDaInscricao correcoes = await _cenario.Correcoes.ObterDaInscricaoAsync(inscricao.Id);
        correcoes.MarcarRetirada(_cenario.Laudo.FormularioCodigo.Valor, arquivo.Id, inscricao.Formulario);
        (await Documentos(inscricao, fim)).Single().Arquivos.Single().Acoes.PodeRemover.Should().BeFalse();
        (await Remover(arquivo, fim)).IsSuccess.Should().BeTrue();
        (await Remover(arquivo, fim.AddTicks(1))).IsSuccess.Should().BeTrue();
        await _cenario.Correcoes.DidNotReceiveWithAnyArgs().GravarAsync(default!, default);
        await _cenario.Inscricoes.DidNotReceiveWithAnyArgs().TentarAvancarRevisaoAsync(default, default, default, default);
    }

    private async Task ConferirLeituraEOperacoes(Inscricao inscricao, ArquivoDaApresentacao arquivo, DateTimeOffset agora, bool permitido, string? codigo)
    {
        DocumentoDaInscricaoDto documento = (await Documentos(inscricao, agora)).Single();
        Result<IniciarEnvioDeDocumentoDaInscricaoDto> envio = await _cenario.Iniciar(_cenario.Laudo, agora: agora);
        Result remocao = await Remover(arquivo, agora);
        documento.Arquivos.Single().Acoes.PodeRemover.Should().Be(permitido);
        documento.Acoes.PodeEnviarArquivo.Should().Be(permitido);
        remocao.IsSuccess.Should().Be(permitido);
        envio.IsSuccess.Should().Be(permitido);
        if (!permitido) remocao.Error!.Code.Should().Be(envio.Error!.Code);
        if (codigo is not null) remocao.Error!.Code.Should().Be(codigo);
    }

    private ArquivoDaApresentacao PrepararArquivo(Inscricao inscricao, DateTimeOffset agora)
    {
        ArquivoDaApresentacao arquivo = _cenario.ArquivoPendente(inscricao, new RelogioFixo(agora));
        arquivo.Confirmar("\"etag\"", new RelogioFixo(agora)).IsSuccess.Should().BeTrue();
        return arquivo;
    }

    private ArquivoDaApresentacao NovoArquivo(Inscricao inscricao, Guid apresentacaoId, DateTimeOffset agora)
    {
        RelogioFixo relogio = new(agora);
        ArquivoDaApresentacao arquivo = ArquivoDaApresentacao.IniciarPendente(DocumentoDoArquivo.DoPreenchimento(apresentacaoId), inscricao.Id,
            _cenario.Laudo, "application/pdf", 2048, relogio, PrazosDoArquivoEnviado.Envio).Value!;
        arquivo.Confirmar("\"etag\"", relogio).IsSuccess.Should().BeTrue();
        return arquivo;
    }

    private async Task<IReadOnlyList<DocumentoDaInscricaoDto>> Documentos(Inscricao inscricao, DateTimeOffset agora)
    {
        CorrecoesDaInscricao correcoes = await _cenario.Correcoes.ObterDaInscricaoAsync(inscricao.Id);
        ArquivosDaInscricao arquivos = await Leitura().CarregarParaOCandidatoAsync(inscricao, correcoes, agora, CancellationToken.None);
        ResultadoDaAvaliacaoDaInscricao avaliacao = FormularioDeTeste.AvaliacaoSemOcultos with
        {
            Documentos = new DocumentosDaInscricao([new DocumentoAvaliado(_cenario.Laudo, SituacaoDoDocumento.Pendente, null, null, [], null)],
                new Dictionary<Guid, IReadOnlyList<PendenciaDaAvaliacao>>(), []),
        };
        AvaliacaoDaInscricaoDto resposta = AvaliacaoDaInscricaoDto.De(avaliacao, _cenario.Configuracao.Cronograma.CronogramaFases,
            arquivos.ParaOCandidato(), await _cenario.ContextoAsync(), Substitute.For<IEnderecoNoAcervoPublico>(), arquivos.Permissao);
        return [.. resposta.Documentos.Fases.SelectMany(f => f.Documentos)];
    }

    private DocumentosEnviadosDaInscricao Leitura() => new(_cenario.Documentos, _cenario.Correcoes, _cenario.ResolverPermissao());

    private Task<Result> Remover(ArquivoDaApresentacao arquivo, DateTimeOffset agora)
    {
        RelogioFixo relogio = new(agora);
        return RemoverArquivoDaInscricaoCommandHandler.Handle(new(_cenario.ProcessoId, arquivo.Id), _cenario.Acesso(relogio: relogio),
            new RemocaoDoArquivoDaInscricao(_cenario.Inscricoes, _cenario.Documentos, _cenario.ArquivosAApagar, _cenario.Correcoes, Leitura(), relogio),
            _cenario.UnidadeDeTrabalho, CancellationToken.None);
    }
}
