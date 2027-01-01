namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands;

using Microsoft.Extensions.Options;

using NSubstitute;

using Unifesspa.UniPlus.Application.Abstractions.ArquivosEnviados;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.Commands.Convocacoes;
using Unifesspa.UniPlus.Selecao.Application.Services;
using Unifesspa.UniPlus.Selecao.Application.Services.ConfirmacaoDoEmail;
using Unifesspa.UniPlus.Selecao.Application.Services.Convocacoes;
using Unifesspa.UniPlus.Selecao.Application.Services.Inscricoes;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.TestSupport;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Publicacao;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

/// <summary>
/// A candidata convocada que envia o formulário da chamada, com cada porta sob controle do teste. O pedido começa correto; as
/// propriedades da convocação mudam o que se tenta.
/// </summary>
internal sealed class CenarioDoEnvioDoFormulario
{
    private readonly List<IDocumentoDaInscricao> _documentos = [];
    private readonly List<ArquivoDaApresentacao> _arquivos = [];
    private readonly Dictionary<Guid, string> _formularios = [];
    private readonly IDocumentoDaInscricaoRepository _repositorioDeDocumentos = Substitute.For<IDocumentoDaInscricaoRepository>();
    private readonly ICorrecaoPendenteRepository _correcoes = Substitute.For<ICorrecaoPendenteRepository>();

    internal CenarioDoEnvioDoFormulario(EnvelopeReidratado? versaoLida = null, params IReadOnlyList<EnvelopeReidratado> anteriores)
    {
        Convocacao = new CenarioDoRascunhoDaConvocacao(versaoLida, anteriores);
        Convocacao.ConvocacaoPedida = Convocacao.ConvocacaoId;
        Convocacao.Precondicao = Convocacao.PrecondicaoAtual;
        Convocacao.Recebido = new(CenarioDoRascunhoDaConvocacao.Resposta(CenarioDoRascunhoDaConvocacao.Dado, "Pescadora"));
        ConfigurarArquivos();
        Confirmacoes.ListarDaConvocacaoAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>()).Returns([]);
        Convocacao.Preenchimentos.GravarEnvioAsync(Arg.Any<PreenchimentoDaConvocacao>(), Arg.Any<CancellationToken>()).Returns(Preenchimento);
        Comprovantes.ContarComprovantesDasConvocacoesAsync(Convocacao.InscricaoId, Arg.Any<CancellationToken>()).Returns(_ => Emitidos);
    }

    internal CenarioDoRascunhoDaConvocacao Convocacao { get; }

    internal Guid Preenchimento { get; } = Guid.CreateVersion7();

    internal IConfirmacaoDoEmailDaBancaRepository Confirmacoes { get; } = Substitute.For<IConfirmacaoDoEmailDaBancaRepository>();

    internal ConfirmacaoDoEmailDaBancaOptions OpcoesDaConfirmacao { get; } = new();

    internal IConferenciaEnderecoGeo Geo { get; set; } = SubmeterDeTeste.ConferenciaQueAceitaTudo();

    internal IVinculoDosDocumentosNoEnvio Vinculo { get; } = Substitute.For<IVinculoDosDocumentosNoEnvio>();

    internal IHistoricoDosDocumentosNoEnvio HistoricoDosDocumentos { get; } = Substitute.For<IHistoricoDosDocumentosNoEnvio>();
    internal IAvaliacoesDaConvocacaoRepository Avaliacoes { get; } = Substitute.For<IAvaliacoesDaConvocacaoRepository>();

    internal IComprovanteDaInscricaoRepository Comprovantes { get; } = Substitute.For<IComprovanteDaInscricaoRepository>();

    internal IReadOnlyList<ComprovantesDoFormularioNaConvocacao> Emitidos { get; set; } = [];

    internal async Task<Result<EnvioRegistrado>> EnviarAsync() => (await EnviarComMensagensAsync()).Resposta;

    internal Task<(Result<EnvioRegistrado> Resposta, IEnumerable<object> Mensagens)> EnviarComMensagensAsync() => EnviarFormularioDaConvocacaoCommandHandler.Handle(
        new(Convocacao.ProcessoId, new(Convocacao.ConvocacaoPedida, Convocacao.FormularioPedido), Convocacao.Recebido, Convocacao.Precondicao),
        Convocacao.Processos, Convocacao.Acesso(), Envio(), Convocacao.Usuario, Convocacao.UnidadeDeTrabalho, CancellationToken.None);

    /// <summary>Um arquivo da convocação para a exigência, verificado ou ainda à espera da verificação.</summary>
    internal ArquivoDaApresentacao Anexar(DocumentoExigido exigencia, bool verificado = true, (string Grupo, string Pessoa)? daPessoa = null)
    {
        RelogioFixo relogio = new(Convocacao.Agora);
        ApresentacaoDeDocumento documento = ApresentacaoDeDocumento.Criar(Convocacao.InscricaoId, Preenchimento, exigencia, daPessoa?.Grupo, daPessoa?.Pessoa).Value!;
        ArquivoDaApresentacao arquivo = ArquivoDaApresentacao.IniciarPendente(DocumentoDoArquivo.DoPreenchimento(documento.Id),
            Convocacao.InscricaoId, exigencia, "application/pdf", 2048, relogio, PrazosDoArquivoEnviado.Envio).Value!;
        arquivo.Confirmar("\"etag-do-put\"", relogio);
        if (verificado)
        {
            arquivo.RegistrarVerificado(2048, new string('a', 64), FormatoPermitido.Pdf);
        }

        _documentos.Add(documento);
        _arquivos.Add(arquivo);
        return arquivo;
    }

    private EnvioDoFormularioDaConvocacao Envio()
    {
        RelogioDoEnvio relogio = new(new RelogioFixo(Convocacao.Agora), DivulgacaoDeTeste.Fuso());
        DocumentosEnviadosDaInscricao enviados = new(
            _repositorioDeDocumentos, _correcoes, new CenarioDosDocumentosDaInscricaoDeTeste().ResolverPermissao());
        ConferenciaDoEnvioDaConvocacao conferencia = new(new AberturaDoPreenchimentoDaConvocacao(Convocacao.Preenchimentos, relogio),
            new ConferenciaDasRespostasDoEnvio(new ConferenciaDoEnderecoDaInscricao(Geo), new ConferenciaDosMunicipiosDaInscricao(Geo)),
            new ArquivosDoFormularioDaConvocacao(enviados, Convocacao.Preenchimentos, _correcoes, relogio), Convocacao.Avaliacao(),
            new ExigenciaDoEmailConfirmado(Confirmacoes, Options.Create(OpcoesDaConfirmacao)), new CadastroEmAnaliseNaConvocacao(Avaliacoes));
        return new(conferencia, Convocacao.Inscricoes, Avaliacoes,
            new RegistroDoEnvioDaConvocacao(Convocacao.Preenchimentos, Vinculo, HistoricoDosDocumentos, Comprovantes));
    }

    private void ConfigurarArquivos()
    {
        _formularios[Preenchimento] = CenarioDoRascunhoDaConvocacao.Formulario;
        _correcoes.ObterDaConvocacaoAsync(Convocacao.InscricaoId, Convocacao.ConvocacaoId, Arg.Any<CancellationToken>())
            .Returns(_ => new CorrecoesDaInscricao(Convocacao.InscricaoId, new Dictionary<string, Guid>(), []));
        _repositorioDeDocumentos.ListarDocumentosDasConvocacoesAsync(Convocacao.InscricaoId, Arg.Any<CancellationToken>())
            .Returns(_ => (IReadOnlyList<IDocumentoDaInscricao>)[.. _documentos]);
        _repositorioDeDocumentos.ListarArquivosDaInscricaoAsync(Convocacao.InscricaoId, Arg.Any<CancellationToken>())
            .Returns(_ => (IReadOnlyList<ArquivoDaApresentacao>)[.. _arquivos]);
        _repositorioDeDocumentos.ListarFormulariosDosPreenchimentosAsync(Convocacao.InscricaoId, Arg.Any<CancellationToken>()).Returns(_formularios);
    }
}
