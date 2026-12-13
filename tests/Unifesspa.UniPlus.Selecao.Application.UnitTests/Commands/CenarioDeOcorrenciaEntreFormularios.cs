namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands;

using System.Text.Json;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Selecao.Application.DTOs;
using Unifesspa.UniPlus.Selecao.Application.Services;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Cronograma;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Formularios;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

internal sealed class CenarioDeOcorrenciaEntreFormularios
{
    private const string Grupo = "DEPENDENTES";
    private const string Ocorrencia = "membro-1";
    private const string FormularioDoGrupo = "FORMULARIO_A";
    public CenarioDosDocumentosDaInscricaoDeTeste Documentos { get; } = new();
    public Inscricao Inscricao { get; private set; } = null!;
    public CorrecoesDaInscricao Correcoes { get; private set; } = null!;

    public void Preparar(bool documentoEnviado)
    {
        ConfigurarFormularios();
        Inscricao enviada = Documentos.ComFormularioEnviado();
        string formularioDoDocumento = Documentos.Certidao.FormularioCodigo.Valor;
        FormulariosDasRespostas formularios = new([], [new(Grupo, FormularioDoGrupo)], [new(FormularioDoGrupo, "INSCRICAO")]);
        FormularioDaInscricao original = Formulario(enviada.Formulario, formularios, false);
        Inscricao = Inscricao.Reidratar(enviada.Id, enviada.ProcessoSeletivoId, enviada.Titular, enviada.Estado,
            original, enviada.Revisao, new DatasDeGravacaoDaInscricao(default, null));
        Dictionary<string, Guid> preenchimentos = new() { [FormularioDoGrupo] = Guid.NewGuid() };
        if (documentoEnviado) preenchimentos.Add(formularioDoDocumento, Guid.NewGuid());
        Correcoes = new CorrecoesDaInscricao(Inscricao.Id, preenchimentos, []);
        Correcoes.Distribuir(Formulario(original, formularios, true), original);
        Documentos.Correcoes.ObterDaInscricaoAsync(Inscricao.Id, Arg.Any<CancellationToken>()).Returns(Correcoes);
        Documentos.Consultas.ConfigurarLeituraDoDono(Inscricao);
    }

    private void ConfigurarFormularios()
    {
        ConfiguracaoPublicada original = Documentos.Configuracao;
        FormularioProcesso modelo = original.Coleta.Formularios.Single(f => f.Codigo == Documentos.Certidao.FormularioCodigo);
        CodigoDoFormulario codigo = CodigoDoFormulario.Criar(FormularioDoGrupo).Value!;
        FormularioProcesso formulario = FormularioProcesso.Criar(new FormularioDeclarado(codigo, modelo.FaseId, modelo.Obrigatorio),
            CronogramaDoProcesso.Do(original.Cronograma.CronogramaFases), modelo.Titulo, modelo.Paginas, modelo.ModeloDeOrigem).Value!;
        DadoColetado campo = DadoColetadoDeTeste.Coletando("CAMPO_DEPENDENTE", 0).DeTexto("LIVRE").NoFormulario(formulario).Construir();
        GrupoColetado grupo = GrupoColetadoDeTeste.Agrupando(Grupo, 100).ComCampos(campo).Construir();
        ColetaDeclarada coleta = original.Coleta;
        ColetaDeclarada nova = new([.. coleta.Campos, campo], [.. coleta.GruposColetados, grupo], [.. coleta.Formularios, formulario],
            coleta.TermosExigidos, coleta.OpcoesDeclaradas, coleta.RegrasDerivacao, coleta.ReferenciaTemporalDados);
        DivulgacaoDeTeste.ConfigurarVersao(Documentos.Processos, Documentos.Codecs, Documentos.Versao,
            ConfiguracaoPublicadaDeTeste.ComColeta(original, nova));
    }

    private static FormularioDaInscricao Formulario(FormularioDaInscricao original, FormulariosDasRespostas formularios, bool comOcorrencia)
    {
        OcorrenciaDeGrupoInscricao[] ocorrencias = comOcorrencia ? [new(Ocorrencia, new Dictionary<string, JsonElement>())] : [];
        PreenchimentoDoCandidato preenchimento = PreenchimentoDoCandidato.Criar(original.Preenchimento.Opcoes, original.Preenchimento.Respostas,
            new Dictionary<string, IReadOnlyList<OcorrenciaDeGrupoInscricao>> { [Grupo] = ocorrencias }, []);
        return FormularioDaInscricao.Reidratar(original.VersaoFormularioId, preenchimento, new Dictionary<string, JsonElement>(),
            new Dictionary<string, DefinicaoDaResposta>(), formularios);
    }

    public async Task ConferirAsync(Result<InscricaoDto> resultado, bool permitido)
    {
        resultado.IsSuccess.Should().BeTrue(resultado.Error?.Message);
        DocumentoDaInscricaoDto documento = resultado.Value!.Avaliacao.Documentos.Fases.SelectMany(f => f.Documentos)
            .Single(d => d.ExigenciaId == Documentos.Certidao.Id && d.OcorrenciaId == Ocorrencia);
        documento.Acoes.PodeEnviarArquivo.Should().Be(permitido);
        Result<IniciarEnvioDeDocumentoDaInscricaoDto> envio = await Documentos.Iniciar(Documentos.Certidao, Ocorrencia);
        envio.IsSuccess.Should().Be(permitido);
        if (!permitido) envio.Error!.Code.Should().Be(DocumentoDaInscricaoErrorCodes.OcorrenciaInvalida);
    }
}
