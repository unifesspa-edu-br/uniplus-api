namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands;

using System.Text.Json;
using System.Text.Json.Nodes;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Application.Abstractions.Respostas;
using Unifesspa.UniPlus.Configuracao.Contracts;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.TestSupport;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Formularios;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

/// <summary>
/// O documento em que um dado é pedido só num formulário acrescentado, ligado a uma fase recusada ou correta, e é usado por um documento
/// exigido, por um cálculo, por uma condição, pelo acréscimo na nota, pelo desempate ou pelo público de uma etapa. Serve à retificação e ao rascunho de processo novo.
/// </summary>
internal static class DadoDeFaseRecusadaDeTeste
{
    public const string DadoQueNinguemPede = "DADO_AUSENTE";
    private const string DadoCalculado = "RENDA_FAMILIAR";
    private const string FormularioRetirado = "AAA_COMPLEMENTO";

    public static BaseLegalDoFadaView BaseLegalDoAcrescimo { get; } =
        new(Guid.CreateVersion7(), "NORMA_DO_ACRESCIMO", "PORTARIA", "Norma de teste", "Área de abrangência", [new("1504208", "Marabá", "PA")]);

    /// <summary>O dado do membro do grupo, aqui como dado do candidato, pedido num item do formulário.</summary>
    public static DadoCandidatoView DadoDoCandidato() =>
        FotoERgReunidosDeTeste.DadoDeMembro() with { Escopo = CodigoComRotulo<EscopoDado>.De(EscopoDado.Candidato) };

    public static DadoCandidatoView DadoForaDosFormularios(DadoCandidatoView pedido) =>
        pedido with { Id = Guid.CreateVersion7(), Codigo = DadoQueNinguemPede, Binding = $"CAMPO_FORMULARIO:{DadoQueNinguemPede}" };

    public static DadoCandidatoView DadoCalculadoNoCatalogo() =>
        DadoDoCandidato() with { Id = Guid.CreateVersion7(), Codigo = DadoCalculado, Origem = CodigoComRotulo<OrigemDado>.De(OrigemDado.Calculado), Binding = $"REGRA_DE_CALCULO:{DadoCalculado}" };

    public static CenarioDasExigenciasNaRetificacao Cenario(UsoDoDado uso, string dado, bool emGrupo = false, string faseDoDadoNoCatalogo = "INSCRICAO")
    {
        CenarioDasExigenciasNaRetificacao cenario = CenarioDasExigenciasNaRetificacao.Criar(
            chaves: [CenarioDasExigenciasNaRetificacao.ChaveDaPublicada], preparar: uso == UsoDoDado.CalculoCita ? processo => PublicarComCalculo(processo, dado) : null);
        DadoCandidatoView pedido = (emGrupo ? FotoERgReunidosDeTeste.DadoDeMembro() : DadoDoCandidato()) with { PontoResolucao = faseDoDadoNoCatalogo };
        IReadOnlyList<DadoCandidatoView> dados = CatalogoDoConjuntoBasico.Com(
            [pedido, DadoForaDosFormularios(pedido)]);
        IDadoCandidatoReader catalogo = Substitute.For<IDadoCandidatoReader>();
        catalogo.ListarAsync(Arg.Any<CancellationToken>()).Returns(dados);
        cenario.Servicos.ComCatalogoDeDados(catalogo);
        cenario.Servicos.CadastrosDaRetificacao.DadosDoCandidato.ListarAsync(Arg.Any<CancellationToken>()).Returns(dados);
        return cenario;
    }

    // A publicação só aceita o cálculo cujo dado é pedido: o formulário facultativo o pede na versão publicada, e a retificação o retira.
    private static void PublicarComCalculo(ProcessoSeletivo processo, string dado)
    {
        CodigoDoFormulario codigo = CodigoDoFormulario.Criar(FormularioRetirado).Value!;
        processo.DefinirFormulario(new FormularioDeclarado(codigo, processo.CronogramaFases.Single().Id, Obrigatorio: false), "Complemento",
            FormularioDeTeste.Paginas(PapelDoFormularioDeTeste.Habilitacao), null, new(null, null), FormularioDeTeste.CatalogoDeTeste).IsSuccess.Should().BeTrue();
        processo.DefinirDadosColetados(codigo,
            [DadoColetadoDeTeste.Coletando(dado, 0).ComRotulo("Dado").ComObrigatoriedade(Obrigatoriedade.Sempre).NaSecao(FormularioDeTeste.Secao).Construir()],
            FormularioDeTeste.CatalogoDeTeste).IsSuccess.Should().BeTrue();
        CondicaoRegraDerivacao condicao = CondicaoRegraDerivacao.Criar(0, dado, Operador.Igual, JsonSerializer.SerializeToElement(true)).Value!;
        processo.DefinirRegrasDerivacao([ConfiguracaoDerivacaoDado.Criar(DadoCalculado, [RegraDerivacaoConfigurada.Criar(0, null, [condicao]).Value!]).Value!])
            .IsSuccess.Should().BeTrue();
    }

    public static JsonObject Enviado(CenarioDasExigenciasNaRetificacao cenario, UsoDoDado uso, string dado, bool faseRecusada, bool emGrupo = false)
    {
        JsonObject enviado = (JsonObject)cenario.Documento.DeepClone();
        JsonArray formularios = enviado["formularios"]!.AsArray();
        formularios.Remove(formularios.SingleOrDefault(static formulario => formulario!["codigo"]!.GetValue<string>() == FormularioRetirado));
        IncluirFormulario(enviado, faseRecusada, emGrupo);
        UsarODado(enviado, uso, dado, faseRecusada);
        return enviado;
    }

    // O cálculo já vem da versão publicada.
    private static void UsarODado(JsonObject enviado, UsoDoDado uso, string dado, bool faseRecusada)
    {
        Action? usar = uso switch
        {
            UsoDoDado.AcrescimoDecide => () => enviado["fada"] = Acrescimo(dado),
            UsoDoDado.DesempateCita => () => enviado["classificacao"]!["criteriosDeDesempate"] = new JsonArray(Desempate(dado)),
            UsoDoDado.PublicoDaEtapaCita => () => enviado["etapas"]![0]!["condicaoDoPublico"] = new JsonArray(new JsonArray(Comparacao(dado, true))),
            UsoDoDado.DocumentoComprova or UsoDoDado.CondicaoCita => () => IncluirExigencia(enviado, uso, dado, faseRecusada),
            _ => null,
        };
        usar?.Invoke();
    }

    private static void IncluirExigencia(JsonObject enviado, UsoDoDado uso, string dado, bool faseRecusada)
    {
        CenarioDasExigenciasNaRetificacao.IncluirSemArquivoDeclarado(enviado, 1, "comprovante_da_familia", "LAUDO_MEDICO");
        UsarNaExigencia(enviado["documentosExigidos"]!["exigencias"]![1]!.AsObject(), uso, dado, noFormularioAcrescentado: !faseRecusada);
    }

    public static JsonObject Comparacao(string dado, JsonNode valor) => new() { ["codigoDoDado"] = dado, ["operador"] = "IGUAL", ["valor"] = valor };

    private static JsonObject Acrescimo(string dado) => new()
    {
        ["aplica"] = true,
        ["regra"] = Regra(RegrasDoCatalogoDeTeste.FadaMultiplicativo),
        ["fator"] = 1.2,
        ["codigoDoDadoDeElegibilidade"] = dado,
        ["baseLegalCodigo"] = BaseLegalDoAcrescimo.Codigo,
    };

    private static JsonObject Desempate(string dado) => new()
    {
        ["regra"] = Regra(RegrasDoCatalogoDeTeste.CondicaoSobreDado),
        ["parametros"] = Comparacao(dado, true),
    };

    private static JsonObject Regra(RegraCatalogo regra) => new() { ["codigo"] = regra.Codigo, ["versao"] = regra.Versao };

    // Dois formulários obrigatórios da mesma fase não se alcançam: com a fase correta, o documento cuja condição cita o dado é pedido no
    // próprio formulário que o coleta. Com a fase recusada ele fica no formulário publicado, para a condição ser conferida.
    private static void UsarNaExigencia(JsonObject exigencia, UsoDoDado uso, string dado, bool noFormularioAcrescentado)
    {
        if (noFormularioAcrescentado)
        {
            exigencia["formularioCodigo"] = FotoERgReunidosDeTeste.FormularioDaFamilia;
        }

        if (uso == UsoDoDado.DocumentoComprova)
        {
            exigencia["dadosComprovados"] = new JsonArray(dado);
            return;
        }

        exigencia["aplicabilidade"] = "CONDICIONAL";
        exigencia["condicoes"] = JsonNode.Parse($$"""[[{"codigoDoDado":"{{dado}}","operador":"IGUAL","valor":true}]]""");
    }

    private static void IncluirFormulario(JsonObject enviado, bool faseRecusada, bool emGrupo)
    {
        if (faseRecusada)
        {
            FotoERgReunidosDeTeste.IncluirFaseRecusada(enviado);
        }

        FotoERgReunidosDeTeste.IncluirFormularioComGrupo(enviado, FotoERgReunidosDeTeste.DefeitoDoFormulario.Nenhum, faseRecusada
            ? FotoERgReunidosDeTeste.SituacaoDaFoto.NoFormularioDeFaseRecusada : FotoERgReunidosDeTeste.SituacaoDaFoto.ValidaNoFormularioDaFamilia);
        if (!emGrupo)
        {
            PedirComoItem(enviado["formularios"]!.AsArray()[^1]!.AsObject());
        }
    }

    private static void PedirComoItem(JsonObject formulario)
    {
        JsonNode campo = formulario["grupos"]![0]!["subitens"]![0]!.DeepClone();
        campo["paginaCodigo"] = "DADOS";
        formulario.Remove("grupos");
        formulario["itens"] = new JsonArray(campo);
    }
}
