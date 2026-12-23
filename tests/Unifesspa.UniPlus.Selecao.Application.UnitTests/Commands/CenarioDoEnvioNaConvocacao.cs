namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands;

using System.Text.Json;

using Microsoft.Extensions.Options;

using NSubstitute;

using Unifesspa.UniPlus.Application.Abstractions.ArquivosEnviados;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.Commands.Convocacoes;
using Unifesspa.UniPlus.Selecao.Application.Commands.DocumentosDaInscricao;
using Unifesspa.UniPlus.Selecao.Application.DTOs;
using Unifesspa.UniPlus.Selecao.Application.Services;
using Unifesspa.UniPlus.Selecao.Application.Services.Convocacoes;
using Unifesspa.UniPlus.Selecao.Application.Services.Inscricoes;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.TestSupport;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Cronograma;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Formularios;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Publicacao;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

/// <summary>
/// A candidata convocada que envia, confirma, remove e consulta os documentos do formulário da chamada: um laudo dela, uma certidão por
/// dependente guardado no rascunho e uma exigência que é de outro formulário. As portas são substituídas.
/// </summary>
internal sealed class CenarioDoEnvioNaConvocacao
{
    internal const string PessoaGuardada = "mae";
    private const string Grupo = "DEPENDENTES";

    private readonly EnvelopeReidratado _versaoLida;
    private readonly List<IDocumentoDaInscricao> _documentos = [];
    private readonly List<ArquivoDaApresentacao> _arquivos = [];
    private readonly Dictionary<Guid, string> _formularios = [];

    /// <param name="outrasPessoas">Dependentes guardados no rascunho além da mãe.</param>
    internal CenarioDoEnvioNaConvocacao(params string[] outrasPessoas)
        : this(dependentesDeOutroFormulario: false, outrasPessoas)
    {
    }

    private CenarioDoEnvioNaConvocacao(bool dependentesDeOutroFormulario, string[] outrasPessoas)
    {
        EnvelopeReidratado semDocumentos = CenarioDoRascunhoDaConvocacao.EnvelopeDoFormulario();
        FormularioProcesso formulario = semDocumentos.Configuracao.Coleta.Formularios[0];
        Laudo = Exigencia("LAUDO", formulario.FaseId!.Value, formulario.Codigo);
        Certidao = Exigencia("CERTIDAO", formulario.FaseId!.Value, formulario.Codigo);
        DeOutroFormulario = Exigencia("RESULTADO", formulario.FaseId!.Value, CodigoDoFormulario.Criar("OUTRO_FORMULARIO").Value!);
        _versaoLida = ComDocumentos(semDocumentos, dependentesDeOutroFormulario ? OutroFormulario(semDocumentos.Configuracao) : formulario);
        Convocacao = new CenarioDoRascunhoDaConvocacao(_versaoLida);
        ConfigurarPortas([PessoaGuardada, .. outrasPessoas]);
        ConfigurarArquivos();
        Correcoes.ObterDaConvocacaoAsync(Convocacao.InscricaoId, Convocacao.ConvocacaoId, Arg.Any<CancellationToken>())
            .Returns(_ => CorrecoesDaConvocacao());
    }

    /// <summary>A mãe foi declarada em outro formulário, e o da chamada só pede a certidão dela.</summary>
    internal static CenarioDoEnvioNaConvocacao ComDependentesDeOutroFormulario() => new(dependentesDeOutroFormulario: true, []);

    internal CenarioDoRascunhoDaConvocacao Convocacao { get; }

    internal EnvelopeReidratado VersaoLida => _versaoLida;

    internal DocumentoExigido Laudo { get; }

    internal DocumentoExigido Certidao { get; }

    internal DocumentoExigido DeOutroFormulario { get; }

    internal Guid PreenchimentoProprio { get; } = Guid.CreateVersion7();

    internal IDocumentoDaInscricaoRepository Documentos { get; } = Substitute.For<IDocumentoDaInscricaoRepository>();
    internal IArquivosAApagarRepository ArquivosAApagar { get; } = Substitute.For<IArquivosAApagarRepository>();

    internal ICorrecaoPendenteRepository Correcoes { get; } = Substitute.For<ICorrecaoPendenteRepository>();

    /// <summary>A correção pendente que já está guardada, depois de o formulário ser enviado nesta convocação.</summary>
    internal CorrecaoPendente? Guardada { get; private set; }

    private bool EnviadoNesta { get; set; }

    private IArquivoDoCandidatoStorage Armazenamento { get; } = Substitute.For<IArquivoDoCandidatoStorage>();

    internal Task<Result<IniciarEnvioDeDocumentoDaInscricaoDto>> IniciarAsync(
        Guid? exigenciaId, string? ocorrenciaId = null, Guid? apresentacaoId = null, string tipoDeMidia = "application/pdf", long? tamanhoBytes = 2048)
    {
        RelogioFixo relogio = new(Convocacao.Agora);
        InicioDoEnvioNaConvocacao inicio = new(Convocacao.Inscricoes, Convocacao.Preenchimentos, Correcoes,
            new ArquivoDoPedidoDeEnvio(Armazenamento, relogio, new DocumentoDoArquivoNovo(Documentos, Correcoes)),
            new RelogioDoEnvio(relogio, DivulgacaoDeTeste.Fuso()));
        IniciarEnvioDeDocumentoNaConvocacaoCommand pedido = new(Convocacao.ProcessoId,
            new(Convocacao.ConvocacaoId, CenarioDoRascunhoDaConvocacao.Formulario), exigenciaId, ocorrenciaId, apresentacaoId, tipoDeMidia, tamanhoBytes);
        Convocacao.ConvocacaoPedida = Convocacao.ConvocacaoId;
        return IniciarEnvioDeDocumentoNaConvocacaoCommandHandler.Handle(
            pedido, Convocacao.Processos, Convocacao.Acesso(), inicio, Convocacao.Usuario, Convocacao.UnidadeDeTrabalho, CancellationToken.None);
    }

    /// <summary>
    /// O arquivo pendente de um documento, criado no instante do cenário. O documento que não é de convocação não sai na lista
    /// delas.
    /// </summary>
    internal ArquivoDaApresentacao ArquivoPendente(
        string formulario = CenarioDoRascunhoDaConvocacao.Formulario, Guid? inscricaoId = null, bool daConvocacao = true) =>
        Enviado(Laudo, pessoa: null, inscricaoId ?? Convocacao.InscricaoId, formulario, daConvocacao);

    /// <summary>O arquivo já verificado de um documento da convocação, da pessoa dada quando a exigência se repete.</summary>
    internal ArquivoDaApresentacao ArquivoVerificado(DocumentoExigido exigencia, string? pessoa = null)
    {
        ArquivoDaApresentacao arquivo = Enviado(
            exigencia, pessoa, Convocacao.InscricaoId, CenarioDoRascunhoDaConvocacao.Formulario, daConvocacao: true);
        RelogioFixo relogio = new(Convocacao.Agora);
        arquivo.Confirmar("\"etag-do-put\"", relogio);
        arquivo.RegistrarVerificado(2048, new string('a', 64), FormatoPermitido.Pdf);
        return arquivo;
    }

    /// <summary>O formulário passa a constar como enviado por esta convocação.</summary>
    internal void EnviarNestaConvocacao()
    {
        EnviadoNesta = true;
        Convocacao.Preenchimentos.ListarSituacoesAsync(Convocacao.InscricaoId, Arg.Any<CancellationToken>()).Returns(
            [new(Convocacao.ConvocacaoId, CenarioDoRascunhoDaConvocacao.Formulario, SituacaoDoPreenchimento.Enviado, Convocacao.Agora)]);
    }

    /// <summary>O arquivo verificado que se acrescentou depois do envio, numa correção pendente desta convocação.</summary>
    internal ArquivoDaApresentacao ArquivoAcrescentado(DocumentoExigido exigencia, Guid? correcaoDeOutraConvocacao = null)
    {
        CorrecaoPendente guardada = CorrecaoGuardada();
        ApresentacaoDaCorrecaoPendente documento = ApresentacaoDaCorrecaoPendente.Criar(
            correcaoDeOutraConvocacao ?? guardada.Id, exigencia, null);
        ArquivoDaApresentacao arquivo = Iniciado(DocumentoDoArquivo.DaCorrecaoPendente(documento.Id), Convocacao.InscricaoId, exigencia);
        RelogioFixo relogio = new(Convocacao.Agora);
        arquivo.Confirmar("\"etag-do-put\"", relogio);
        arquivo.RegistrarVerificado(2048, new string('a', 64), FormatoPermitido.Pdf);
        _documentos.Add(documento);
        Registrar(arquivo);
        return arquivo;
    }

    /// <summary>A retirada de um arquivo enviado, já guardada na correção pendente desta convocação.</summary>
    internal void RetiradaGuardada(ArquivoDaApresentacao arquivo) => CorrecaoGuardada().MarcarRetirada(arquivo.Id);

    private CorrecaoPendente CorrecaoGuardada() => Guardada ??= CorrecaoPendente.Criar(
        Convocacao.InscricaoId, PreenchimentoProprio,
        FormularioDaInscricao.Inicial(Guid.CreateVersion7(), PersonasDeTeste.FernandaDrumond));

    /// <summary>O resumo do formulário como a lista das convocações o mostra.</summary>
    internal async Task<FormularioDaConvocacaoResumoDto> ResumoNaListaAsync()
    {
        Result<ConvocacoesDaPessoa> daPessoa = await Convocacao.Acesso().ListarAsync(
            Convocacao.ProcessoId, Convocacao.Usuario, "ler as convocações", CancellationToken.None);
        IReadOnlyList<ConvocacaoDaInscricaoDto> lidas = await Convocacao.Resumos(Correcoes, Documentos)
            .LerAsync(daPessoa.Value!, new(Convocacao.Agora, DivulgacaoDeTeste.Fuso().Resolver().Value!), CancellationToken.None);
        return lidas.Single().Formularios.Single();
    }

    /// <summary>A prévia do formulário com o que está guardado, sem nada a mais na tela.</summary>
    internal async Task<Result<DocumentosDaInscricaoDto>> AvaliarNaTelaAsync()
    {
        Convocacao.ConvocacaoPedida = Convocacao.ConvocacaoId;
        Result<FormularioDeUmaConvocacao> pedido = await Convocacao.Acesso().ObterFormularioAsync(Convocacao.ProcessoId,
            new(Convocacao.ConvocacaoId, CenarioDoRascunhoDaConvocacao.Formulario), Convocacao.Usuario, CancellationToken.None);
        PreviaDoFormularioDaConvocacao previa = new(Convocacao.Preenchimentos, Substitute.For<IEnderecoNoAcervoPublico>(),
            ArquivosDoFormulario(Enviados(), new RelogioFixo(Convocacao.Agora)), Convocacao.Avaliacao());
        return await previa.AvaliarAsync(pedido.Value!, new(), CancellationToken.None);
    }

    internal Task<(Result<ArquivoDaApresentacaoDto> Resposta, IEnumerable<object> Mensagens)> ConfirmarAsync(
        Guid arquivoId, string etag = "\"etag-do-put\"")
    {
        Convocacao.ConvocacaoPedida = Convocacao.ConvocacaoId;
        ConfirmarEnvioDeDocumentoNaConvocacaoCommand pedido = new(
            Convocacao.ProcessoId, new(Convocacao.ConvocacaoId, CenarioDoRascunhoDaConvocacao.Formulario), arquivoId, etag);
        return ConfirmarEnvioDeDocumentoNaConvocacaoCommandHandler.Handle(pedido, Convocacao.Processos, Convocacao.Acesso(),
            ArquivoEnviado(), Convocacao.Usuario, Convocacao.UnidadeDeTrabalho, CancellationToken.None);
    }

    internal Task<Result> RemoverAsync(Guid arquivoId)
    {
        Convocacao.ConvocacaoPedida = Convocacao.ConvocacaoId;
        RemoverArquivoDaConvocacaoCommand pedido = new(
            Convocacao.ProcessoId, new(Convocacao.ConvocacaoId, CenarioDoRascunhoDaConvocacao.Formulario), arquivoId);
        return RemoverArquivoDaConvocacaoCommandHandler.Handle(pedido, Convocacao.Processos, Convocacao.Acesso(),
            ArquivoEnviado(), Convocacao.Usuario, Convocacao.UnidadeDeTrabalho, CancellationToken.None);
    }

    internal Task<Result> DescartarCorrecaoAsync()
    {
        Convocacao.ConvocacaoPedida = Convocacao.ConvocacaoId;
        Documentos.ListarDocumentosPorCorrecoesAsync(Arg.Any<CorrecoesDaInscricao>(), Arg.Any<CancellationToken>())
            .Returns(chamada => (IReadOnlyList<ApresentacaoDaCorrecaoPendente>)[.. _documentos.OfType<ApresentacaoDaCorrecaoPendente>()
                .Where(d => chamada.Arg<CorrecoesDaInscricao>().Todas.Any(c => c.Id == d.CorrecaoPendenteId))]);
        DescarteDaCorrecaoPendente descarte = new(Convocacao.Inscricoes, Correcoes, Documentos, ArquivosAApagar, new RelogioFixo(Convocacao.Agora));
        DescartarCorrecaoPendenteDaConvocacaoCommand pedido = new(
            Convocacao.ProcessoId, new(Convocacao.ConvocacaoId, CenarioDoRascunhoDaConvocacao.Formulario));
        return DescartarCorrecaoPendenteDaConvocacaoCommandHandler.Handle(pedido, Convocacao.Acesso(), Correcoes, descarte,
            Convocacao.Usuario, Convocacao.UnidadeDeTrabalho, CancellationToken.None);
    }

    private ArquivoEnviadoNaConvocacao ArquivoEnviado()
    {
        RelogioFixo relogio = new(Convocacao.Agora);
        DocumentosEnviadosDaInscricao enviados = Enviados();
        return new(Acesso(relogio), enviados, ArquivosDoFormulario(enviados, relogio),
            new ConfirmacaoDoEnvioDeDocumento(Convocacao.Inscricoes, Documentos, enviados, Options.Create(new ReconciliacaoDaVerificacaoOptions()), relogio),
            new RemocaoDoArquivoDaInscricao(Convocacao.Inscricoes, Documentos, ArquivosAApagar, Correcoes, enviados, relogio));
    }

    private AcessoAoDocumentoDaInscricao Acesso(RelogioFixo relogio) => new(Convocacao.Consultas, Documentos, Convocacao.Usuario,
        new PeriodoDaInscricaoResolver(Convocacao.Processos, Substitute.For<IRegistroCodecsEnvelope>(), DivulgacaoDeTeste.Fuso()),
        relogio, new InscricaoDoDono(Convocacao.Consultas, Convocacao.Usuario));

    private DocumentosEnviadosDaInscricao Enviados() =>
        new(Documentos, Correcoes, new CenarioDosDocumentosDaInscricaoDeTeste().ResolverPermissao());

    private ArquivosDoFormularioDaConvocacao ArquivosDoFormulario(DocumentosEnviadosDaInscricao enviados, RelogioFixo relogio) =>
        new(enviados, Convocacao.Preenchimentos, Correcoes, new RelogioDoEnvio(relogio, DivulgacaoDeTeste.Fuso()));

    private ArquivoDaApresentacao Enviado(
        DocumentoExigido exigencia, string? pessoa, Guid inscricao, string formulario, bool daConvocacao)
    {
        ApresentacaoDeDocumento documento = ApresentacaoDeDocumento.Criar(
            inscricao, Guid.CreateVersion7(), exigencia, pessoa is null ? null : Grupo, pessoa).Value!;
        ArquivoDaApresentacao arquivo = Iniciado(DocumentoDoArquivo.DoPreenchimento(documento.Id), inscricao, exigencia);
        if (daConvocacao)
        {
            _documentos.Add(documento);
        }

        _formularios[documento.PreenchimentoId] = formulario;
        Registrar(arquivo);
        return arquivo;
    }

    private ArquivoDaApresentacao Iniciado(DocumentoDoArquivo documento, Guid inscricao, DocumentoExigido exigencia) =>
        ArquivoDaApresentacao.IniciarPendente(documento, inscricao, exigencia, "application/pdf", 2048,
            new RelogioFixo(Convocacao.Agora), PrazosDoArquivoEnviado.Envio).Value!;

    private void Registrar(ArquivoDaApresentacao arquivo)
    {
        _arquivos.Add(arquivo);
        Documentos.ObterArquivoAsync(arquivo.Id, Arg.Any<CancellationToken>()).Returns(arquivo);
    }

    private CorrecoesDaInscricao CorrecoesDaConvocacao()
    {
        Dictionary<string, Guid> enviados = new(StringComparer.Ordinal);
        if (EnviadoNesta)
        {
            enviados[CenarioDoRascunhoDaConvocacao.Formulario] = PreenchimentoProprio;
            _formularios[PreenchimentoProprio] = CenarioDoRascunhoDaConvocacao.Formulario;
        }

        return new(Convocacao.InscricaoId, enviados, EnviadoNesta && Guardada is not null ? [Guardada] : []);
    }

    private void ConfigurarArquivos()
    {
        Documentos.ListarDocumentosDasConvocacoesAsync(Convocacao.InscricaoId, Arg.Any<CancellationToken>())
            .Returns(_ => (IReadOnlyList<IDocumentoDaInscricao>)[.. _documentos]);
        Documentos.ListarArquivosDaInscricaoAsync(Convocacao.InscricaoId, Arg.Any<CancellationToken>())
            .Returns(_ => (IReadOnlyList<ArquivoDaApresentacao>)[.. _arquivos]);
        Documentos.ListarFormulariosDosPreenchimentosAsync(Convocacao.InscricaoId, Arg.Any<CancellationToken>()).Returns(_formularios);
        Documentos.TentarReivindicarConfirmacaoAsync(
            Arg.Any<Guid>(), Arg.Any<string>(), Arg.Any<DateTimeOffset>(), Arg.Any<DateTimeOffset>(), Arg.Any<CancellationToken>()).Returns(true);
    }

    private static DocumentoExigido Exigencia(string codigo, Guid faseId, CodigoDoFormulario formulario) => DocumentoExigidoDeTeste.Novo()
        .NaFase(faseId)
        .NoFormulario(formulario)
        .ComTipo(codigo, codigo, "PESSOAL")
        .Facultativa()
        .ComFormatos(FormatosPermitidos.Criar(false, [("PDF", null)]).Value!)
        .Criar().Value!;

    private static FormularioProcesso OutroFormulario(ConfiguracaoPublicada configuracao)
    {
        FormularioProcesso daChamada = configuracao.Coleta.Formularios[0];
        return FormularioProcesso.Criar(
            new FormularioDeclarado(CodigoDoFormulario.Criar("OUTRO_FORMULARIO").Value!, daChamada.FaseId, daChamada.Obrigatorio),
            CronogramaDoProcesso.Do(configuracao.Cronograma.CronogramaFases), daChamada.Titulo, daChamada.Paginas, daChamada.ModeloDeOrigem).Value!;
    }

    private EnvelopeReidratado ComDocumentos(EnvelopeReidratado lida, FormularioProcesso dosDependentes)
    {
        GrupoColetado grupo = GrupoColetadoDeTeste.Agrupando(Grupo, 100)
            .ComCampos(DadoColetadoDeTeste.Coletando("DADO_DEPENDENTE", 0).NoFormulario(dosDependentes).Construir())
            .Construir();
        return new EnvelopeReidratado(Configuracao(lida.Configuracao, grupo, dosDependentes), lida.Dados, lida.HashDocumento, lida.FusoHorario,
            retificacao: null, conformidade: null, lida.DadosDeCatalogo);
    }

    private ConfiguracaoPublicada Configuracao(ConfiguracaoPublicada conforme, GrupoColetado grupo, FormularioProcesso dosDependentes) => new(
        new CronogramaDeclarado(ConfiguracaoPublicadaDeTeste.Localidade, null, [.. conforme.Cronograma.CronogramaFases]),
        new AvaliacaoDeclarada(conforme.Avaliacao.Etapas, conforme.Avaliacao.CriteriosDesempate, conforme.Avaliacao.Classificacao),
        new VagasDeclaradas(conforme.Vagas.DistribuicaoVagas, new(1, false), conforme.Vagas.Fada is not null,
            conforme.Vagas.Fada, null, conforme.Vagas.AtendimentoEspecializado, null),
        new ExigenciasDeclaradas([Laudo, Certidao, DeOutroFormulario],
        [
            RegraDeComprovacao.CriarRegraDeDocumento(Laudo, 0).Value!,
            RegraDeComprovacao.CriarRegraDeDocumento(Certidao, 1, grupoDoFormularioParaRepeticao: Grupo).Value!,
            RegraDeComprovacao.CriarRegraDeDocumento(DeOutroFormulario, 2).Value!,
        ]),
        new ColetaDeclarada(ConfiguracaoPublicadaDeTeste.CamposDaColeta(conforme.Coleta.Itens, [grupo]), [grupo],
            [.. conforme.Coleta.Formularios.Append(dosDependentes).Distinct()], [],
            [], [], null),
        new DivulgacaoETaxaDeclaradas(null, null), null);

    private void ConfigurarPortas(IReadOnlyList<string> guardadas)
    {
        Dictionary<string, IReadOnlyList<OcorrenciaDeGrupoInscricao>> pessoas = new(StringComparer.Ordinal)
        {
            [Grupo] = [.. guardadas.Select(static id => new OcorrenciaDeGrupoInscricao(id, new Dictionary<string, JsonElement>(StringComparer.Ordinal)))],
        };
        Convocacao.Preenchimentos.ObterConteudoAsync(Arg.Any<Guid>(), Arg.Any<IReadOnlyCollection<string>>(), Arg.Any<Guid>(), Arg.Any<CancellationToken>())
            .Returns(PreenchimentoDoCandidato.Criar(OpcoesDeCursoDaInscricao.Reidratar(null, null),
                new Dictionary<string, JsonElement>(StringComparer.Ordinal), pessoas, []));
        Convocacao.Preenchimentos.ObterOuCriarAsync(Arg.Any<Guid>(), Arg.Any<ConvocacaoDoPreenchimento>(), Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(PreenchimentoProprio);
        Armazenamento.GerarUrlUploadAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<TimeSpan>(), Arg.Any<CancellationToken>())
            .Returns("https://armazenamento.exemplo/envio");
    }
}
