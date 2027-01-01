namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands;

using System.Text.Json;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.DTOs;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Formularios;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Publicacao;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

/// <summary>
/// O edital que pede dois itens entre o comprovante de residência e o RG ou a CNH de cada pessoa da família, com as pessoas
/// que Helena informa, Marina e Otávio. Pessoas fictícias.
/// </summary>
internal sealed class EditalComDocumentoPorPessoaDeTeste
{
    internal const string Grupo = "FAMILIA";
    internal const string Marina = "marina";
    internal const string Otavio = "otavio";

    private const string NomeDaPessoa = "NOME_MEMBRO_FAMILIA";

    internal EditalComDocumentoPorPessoaDeTeste(Guid faseId, CodigoDoFormulario formulario)
    {
        Residencia = Exigencia(faseId, formulario, "RESIDENCIA", "Comprovante de residência");
        Rg = Exigencia(faseId, formulario, "RG", "RG");
        Cnh = Exigencia(faseId, formulario, "CNH", "CNH");
    }

    internal DocumentoExigido Residencia { get; }

    internal DocumentoExigido Rg { get; }

    internal DocumentoExigido Cnh { get; }

    /// <summary>A inscrição de um processo com esse edital, pronta para enviar.</summary>
    internal static (CenarioDoEnvioDeTeste Cenario, EditalComDocumentoPorPessoaDeTeste Edital) NaInscricao(params DadoColetado[] outrosItens)
    {
        EditalComDocumentoPorPessoaDeTeste edital = null!;
        CenarioDoEnvioDeTeste cenario = new(PersonasDeTeste.FernandaDrumond, FormularioDoEnvioDeTeste.MontarVersaoComItemObrigatorioETermo(
            outrosItens, grupos: [Familia()], exigencias: processo =>
            {
                edital = new(processo.CronogramaFases.First(static f => f.ColetaInscricao).Id,
                    FormularioDeTeste.CodigoDoPapel(PapelDoFormularioDeTeste.Inscricao));
                return (edital.Documentos, edital.Regras);
            }));
        return (cenario, edital);
    }

    /// <summary>O formulário da chamada de um processo com esse edital, com as pessoas informadas e a profissão respondida.</summary>
    internal static (CenarioDoEnvioDoFormulario Cenario, EditalComDocumentoPorPessoaDeTeste Edital) NaConvocacao()
    {
        EnvelopeReidratado simples = CenarioDoRascunhoDaConvocacao.EnvelopeDoFormulario();
        FormularioProcesso formulario = simples.Configuracao.Coleta.Formularios[0];
        EditalComDocumentoPorPessoaDeTeste edital = new(formulario.FaseId!.Value, formulario.Codigo);
        CenarioDoEnvioDoFormulario cenario = new(edital.Publicado(simples, formulario));
        cenario.Convocacao.Recebido = new(CenarioDoRascunhoDaConvocacao.Resposta(CenarioDoRascunhoDaConvocacao.Dado, "Pescadora"), Pessoas());
        return (cenario, edital);
    }

    internal IReadOnlyList<DocumentoExigido> Documentos => [Residencia, Rg, Cnh];

    internal IReadOnlyList<RegraDeComprovacao> Regras => [RegraDeComprovacao.CriarGrupo(
        new(FormaDeComprovacao.QuantidadeMinimaDeItens, 2, null), 0, [],
        [RegraDeComprovacao.CriarRegraDeDocumento(Residencia, 0).Value!, IdentidadeDeCadaPessoa()]).Value!];

    internal (string?, string, string) FaltaDaResidencia => ($"documentos.{Residencia.Id}",
        InscricaoErrorCodes.DocumentoObrigatorioAusente, "Envie o documento obrigatório: Comprovante de residência.");

    internal (string?, string, string) FaltaDe(string pessoa) => ($"documentos.{Rg.Id}.{pessoa}",
        InscricaoErrorCodes.DocumentoObrigatorioAusente, "Envie os documentos obrigatórios conforme o edital: RG ou CNH.");

    internal static GrupoColetado Familia(FormularioProcesso? formulario = null) => GrupoColetadoDeTeste.Agrupando(Grupo, 100)
        .ComCampos(DadoColetadoDeTeste.Coletando(NomeDaPessoa, 0).DeTexto("LIVRE").NoFormulario(formulario).Construir())
        .Construir();

    // Informadas na ordem inversa da que as recusas seguem, que é a do identificador; o nome não pode sair em recusa alguma.
    internal static Dictionary<string, IReadOnlyList<OcorrenciaDeGrupoInscricaoInput>> Pessoas() => new(StringComparer.Ordinal)
    {
        [Grupo] = [Pessoa(Otavio, "Otávio"), Pessoa(Marina, "Marina")],
    };

    internal static IEnumerable<(string?, string, string)> Sequencia(IEnumerable<FieldError> recusas) =>
        recusas.Select(static r => (r.Field, r.Error.Code, r.Error.Message));

    private EnvelopeReidratado Publicado(EnvelopeReidratado simples, FormularioProcesso formulario)
    {
        GrupoColetado familia = Familia(formulario);
        ConfiguracaoPublicada lida = simples.Configuracao;
        ConfiguracaoPublicada comDocumentos = new(lida.Cronograma, lida.Avaliacao, lida.Vagas, new ExigenciasDeclaradas(Documentos, Regras),
            new ColetaDeclarada(ConfiguracaoPublicadaDeTeste.CamposDaColeta(lida.Coleta.Itens, [familia]), [familia], lida.Coleta.Formularios, [], [], [], null),
            lida.DivulgacaoETaxa, null);
        return new(comDocumentos, simples.Dados, simples.HashDocumento, simples.FusoHorario, retificacao: null, conformidade: null,
            simples.DadosDeCatalogo);
    }

    private RegraDeComprovacao IdentidadeDeCadaPessoa() => RegraDeComprovacao.CriarGrupo(
        new(FormaDeComprovacao.QuantidadeMinimaDeItens, 1, null), 1, [],
        [RegraDeComprovacao.CriarRegraDeDocumento(Rg, 0).Value!, RegraDeComprovacao.CriarRegraDeDocumento(Cnh, 1).Value!],
        grupoDoFormularioParaRepeticao: Grupo).Value!;

    private static OcorrenciaDeGrupoInscricaoInput Pessoa(string id, string nome) => new(
        id, new Dictionary<string, JsonElement>(StringComparer.Ordinal) { [NomeDaPessoa] = JsonSerializer.SerializeToElement(nome) });

    private static DocumentoExigido Exigencia(Guid faseId, CodigoDoFormulario formulario, string codigo, string nome) =>
        DocumentoExigidoDeTeste.Novo()
            .NaFase(faseId)
            .NoFormulario(formulario)
            .ComTipo(codigo, nome, "PESSOAL")
            .ComFormatos(FormatosPermitidos.Criar(false, [("PDF", null)]).Value!)
            .Criar().Value!;
}
