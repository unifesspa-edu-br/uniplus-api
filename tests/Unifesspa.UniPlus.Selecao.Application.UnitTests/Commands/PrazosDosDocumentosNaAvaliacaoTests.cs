namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.DTOs;
using Unifesspa.UniPlus.Selecao.Application.Services;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Cronograma;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Formularios;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Publicacao;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

public sealed class PrazosDosDocumentosNaAvaliacaoTests
{
    private readonly CenarioDosDocumentosDaInscricaoDeTeste _cenario = new();
    private static readonly DateTimeOffset Agora = DivulgacaoDeTeste.DentroDoPeriodo;

    [Fact]
    public async Task DoisFormulariosComPrazosDiferentes_CadaDocumentoEArquivoUsaSeuPrazo()
    {
        CodigoDoFormulario outroCodigo = CodigoDoFormulario.Criar("OUTRO").Value!;
        ConfigurarPrazos(outroCodigo);
        Inscricao inscricao = _cenario.Rascunho();
        DocumentoExigido outro = DocumentoExigidoDeTeste.Novo().NaFase(_cenario.Laudo.ExigidoNaFaseId)
            .NoFormulario(outroCodigo).ComTipo("OUTRO", "Outro documento", "PESSOAL").Criar().Value!;
        ArquivoDaApresentacao primeiro = _cenario.ArquivoPendente(inscricao, new RelogioFixo(Agora));
        primeiro.Confirmar("\"etag\"", new RelogioFixo(Agora)).IsSuccess.Should().BeTrue();
        await ConfigurarOutroArquivo(inscricao, primeiro, outro);
        IReadOnlyList<DocumentoDaInscricaoDto> documentos = await Avaliar(inscricao, outro);
        documentos.Single(d => d.ExigenciaId == _cenario.Laudo.Id).Acoes.PodeEnviarArquivo.Should().BeFalse();
        documentos.Single(d => d.ExigenciaId == _cenario.Laudo.Id).Arquivos.Single().Acoes.PodeRemover.Should().BeFalse();
        documentos.Single(d => d.ExigenciaId == outro.Id).Acoes.PodeEnviarArquivo.Should().BeTrue();
        documentos.Single(d => d.ExigenciaId == outro.Id).Arquivos.Single().Acoes.PodeRemover.Should().BeTrue();
    }

    private void ConfigurarPrazos(CodigoDoFormulario outroCodigo)
    {
        ConfiguracaoPublicada original = _cenario.Configuracao;
        FormularioProcesso modelo = original.Coleta.Formularios.Single(f => f.Codigo == _cenario.Laudo.FormularioCodigo);
        CronogramaDoProcesso cronograma = CronogramaDoProcesso.Do(original.Cronograma.CronogramaFases);
        FormularioProcesso primeiro = Copiar(modelo, modelo.Codigo, cronograma);
        FormularioProcesso segundo = Copiar(modelo, outroCodigo, cronograma);
        primeiro.DeclararPrazoDeEnvio(new JanelaDeTempo(null, Agora.AddTicks(-1)));
        segundo.DeclararPrazoDeEnvio(new JanelaDeTempo(null, Agora.AddDays(1)));
        ColetaDeclarada coleta = original.Coleta;
        ColetaDeclarada nova = new(coleta.Campos, coleta.GruposColetados,
            [.. coleta.Formularios.Where(f => f.Codigo != modelo.Codigo), primeiro, segundo],
            coleta.TermosExigidos, coleta.OpcoesDeclaradas, coleta.RegrasDerivacao, coleta.ReferenciaTemporalDados);
        ConfiguracaoPublicada configuracao = new(original.Cronograma, original.Avaliacao, original.Vagas, original.Exigencias, nova, original.DivulgacaoETaxa, original.IdentificadorLegivel);
        DivulgacaoDeTeste.ConfigurarVersao(_cenario.Processos, _cenario.Codecs, _cenario.Versao, configuracao);
    }

    private static FormularioProcesso Copiar(FormularioProcesso modelo, CodigoDoFormulario codigo, CronogramaDoProcesso cronograma) =>
        FormularioProcesso.Criar(new FormularioDeclarado(codigo, modelo.FaseId, modelo.Obrigatorio), cronograma,
            modelo.Titulo, modelo.Paginas, modelo.ModeloDeOrigem).Value!;

    private async Task ConfigurarOutroArquivo(Inscricao inscricao, ArquivoDaApresentacao primeiro, DocumentoExigido outro)
    {
        ApresentacaoDeDocumento primeira = (await _cenario.Documentos.ObterApresentacaoAsync(primeiro.ApresentacaoId!.Value))!;
        ApresentacaoDeDocumento segunda = ApresentacaoDeDocumento.Criar(inscricao.Id, Guid.NewGuid(), outro, null, null).Value!;
        RelogioFixo relogio = new(Agora);
        ArquivoDaApresentacao arquivo = ArquivoDaApresentacao.IniciarPendente(DocumentoDoArquivo.DoPreenchimento(segunda.Id), inscricao.Id,
            outro, "application/pdf", 2048, relogio, TimeSpan.FromMinutes(15)).Value!;
        arquivo.Confirmar("\"etag\"", relogio).IsSuccess.Should().BeTrue();
        _cenario.Documentos.ListarApresentacoesDaInscricaoAsync(inscricao.Id, Arg.Any<CancellationToken>()).Returns([primeira, segunda]);
        _cenario.Documentos.ListarArquivosDaInscricaoAsync(inscricao.Id, Arg.Any<CancellationToken>()).Returns([primeiro, arquivo]);
        _cenario.Documentos.ListarFormulariosDosPreenchimentosAsync(inscricao.Id, Arg.Any<CancellationToken>()).Returns(
            new Dictionary<Guid, string> { [primeira.PreenchimentoId] = _cenario.Laudo.FormularioCodigo.Valor, [segunda.PreenchimentoId] = outro.FormularioCodigo.Valor });
    }

    private async Task<IReadOnlyList<DocumentoDaInscricaoDto>> Avaliar(Inscricao inscricao, DocumentoExigido outro)
    {
        CorrecoesDaInscricao correcoes = await _cenario.Correcoes.ObterDaInscricaoAsync(inscricao.Id);
        DocumentosEnviadosDaInscricao leitura = new(_cenario.Documentos, _cenario.Correcoes, _cenario.ResolverPermissao());
        ArquivosDaInscricao arquivos = await leitura.CarregarParaOCandidatoAsync(inscricao, correcoes, Agora, CancellationToken.None);
        ResultadoDaAvaliacaoDaInscricao avaliacao = FormularioDeTeste.AvaliacaoSemOcultos with
        {
            Documentos = new DocumentosDaInscricao([new(_cenario.Laudo, SituacaoDoDocumento.Pendente, null, null, [], null),
                new(outro, SituacaoDoDocumento.Pendente, null, null, [], null)], new Dictionary<Guid, IReadOnlyList<PendenciaDaAvaliacao>>(), []),
        };
        AvaliacaoDaInscricaoDto resposta = AvaliacaoDaInscricaoDto.De(avaliacao, _cenario.Configuracao.Cronograma.CronogramaFases,
            arquivos.ParaOCandidato(), await _cenario.ContextoAsync(), Substitute.For<IEnderecoNoAcervoPublico>(), arquivos.Permissao);
        return [.. resposta.Documentos.Fases.SelectMany(f => f.Documentos)];
    }
}
