namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands;

using System.Text.Json;

using NSubstitute;

using Unifesspa.UniPlus.Application.Abstractions.ArquivosEnviados;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.Commands.Convocacoes;
using Unifesspa.UniPlus.Selecao.Application.DTOs;
using Unifesspa.UniPlus.Selecao.Application.Services.Convocacoes;
using Unifesspa.UniPlus.Selecao.Application.Services.Inscricoes;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.TestSupport;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Cronograma;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Formularios;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Publicacao;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

/// <summary>
/// A candidata convocada que envia os documentos do formulário da chamada: um laudo dela, uma certidão por dependente guardado
/// no rascunho e uma exigência que é de outro formulário. As portas são substituídas.
/// </summary>
internal sealed class CenarioDoEnvioNaConvocacao
{
    internal const string PessoaGuardada = "mae";
    private const string Grupo = "DEPENDENTES";

    private readonly EnvelopeReidratado _versaoLida;

    internal CenarioDoEnvioNaConvocacao()
    {
        EnvelopeReidratado semDocumentos = CenarioDoRascunhoDaConvocacao.EnvelopeDoFormulario();
        FormularioProcesso formulario = semDocumentos.Configuracao.Coleta.Formularios[0];
        Laudo = Exigencia("LAUDO", formulario.FaseId!.Value, formulario.Codigo);
        Certidao = Exigencia("CERTIDAO", formulario.FaseId!.Value, formulario.Codigo);
        DeOutroFormulario = Exigencia("RESULTADO", formulario.FaseId!.Value, CodigoDoFormulario.Criar("OUTRO_FORMULARIO").Value!);
        _versaoLida = ComDocumentos(semDocumentos, formulario);
        Convocacao = new CenarioDoRascunhoDaConvocacao(_versaoLida);
        ConfigurarPortas();
    }

    internal CenarioDoRascunhoDaConvocacao Convocacao { get; }

    internal DocumentoExigido Laudo { get; }

    internal DocumentoExigido Certidao { get; }

    internal DocumentoExigido DeOutroFormulario { get; }

    internal Guid PreenchimentoProprio { get; } = Guid.CreateVersion7();

    internal IDocumentoDaInscricaoRepository Documentos { get; } = Substitute.For<IDocumentoDaInscricaoRepository>();

    private IArquivoDoCandidatoStorage Armazenamento { get; } = Substitute.For<IArquivoDoCandidatoStorage>();

    internal Task<Result<IniciarEnvioDeDocumentoDaInscricaoDto>> IniciarAsync(
        Guid? exigenciaId, string? ocorrenciaId = null, Guid? apresentacaoId = null, string tipoDeMidia = "application/pdf", long? tamanhoBytes = 2048)
    {
        RelogioFixo relogio = new(Convocacao.Agora);
        InicioDoEnvioNaConvocacao inicio = new(Convocacao.Inscricoes, Convocacao.Preenchimentos,
            new ArquivoDoPedidoDeEnvio(Armazenamento, relogio, new DocumentoDoArquivoNovo(Documentos, Substitute.For<ICorrecaoPendenteRepository>())),
            new RelogioDoEnvio(relogio, DivulgacaoDeTeste.Fuso()));
        IniciarEnvioDeDocumentoNaConvocacaoCommand pedido = new(Convocacao.ProcessoId,
            new(Convocacao.ConvocacaoId, CenarioDoRascunhoDaConvocacao.Formulario), exigenciaId, ocorrenciaId, apresentacaoId, tipoDeMidia, tamanhoBytes);
        Convocacao.ConvocacaoPedida = Convocacao.ConvocacaoId;
        return IniciarEnvioDeDocumentoNaConvocacaoCommandHandler.Handle(
            pedido, Convocacao.Processos, Convocacao.Acesso(), inicio, Convocacao.Usuario, Convocacao.UnidadeDeTrabalho, CancellationToken.None);
    }

    private static DocumentoExigido Exigencia(string codigo, Guid faseId, CodigoDoFormulario formulario) => DocumentoExigidoDeTeste.Novo()
        .NaFase(faseId)
        .NoFormulario(formulario)
        .ComTipo(codigo, codigo, "PESSOAL")
        .Facultativa()
        .ComFormatos(FormatosPermitidos.Criar(false, [("PDF", null)]).Value!)
        .Criar().Value!;

    private EnvelopeReidratado ComDocumentos(EnvelopeReidratado lida, FormularioProcesso formulario)
    {
        GrupoColetado grupo = GrupoColetadoDeTeste.Agrupando(Grupo, 100)
            .ComCampos(DadoColetadoDeTeste.Coletando("DADO_DEPENDENTE", 0).NoFormulario(formulario).Construir())
            .Construir();
        return new EnvelopeReidratado(Configuracao(lida.Configuracao, grupo), lida.Dados, lida.HashDocumento, lida.FusoHorario,
            retificacao: null, conformidade: null, lida.DadosDeCatalogo);
    }

    private ConfiguracaoPublicada Configuracao(ConfiguracaoPublicada conforme, GrupoColetado grupo) => new(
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
        new ColetaDeclarada(ConfiguracaoPublicadaDeTeste.CamposDaColeta(conforme.Coleta.Itens, [grupo]), [grupo], conforme.Coleta.Formularios, [],
            [], [], null),
        new DivulgacaoETaxaDeclaradas(null, null), null);

    private void ConfigurarPortas()
    {
        Dictionary<string, IReadOnlyList<OcorrenciaDeGrupoInscricao>> pessoas = new(StringComparer.Ordinal)
        {
            [Grupo] = [new OcorrenciaDeGrupoInscricao(PessoaGuardada, new Dictionary<string, JsonElement>(StringComparer.Ordinal))],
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
