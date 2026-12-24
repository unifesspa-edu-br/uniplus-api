namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands;

using System.Text.Json.Nodes;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Application.Abstractions.Respostas;
using Unifesspa.UniPlus.Configuracao.Contracts;
using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Application.Queries.ProcessosSeletivos.Retificacao;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.TestSupport;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Errors;

/// <summary>A retificação que inclui um formulário com grupo e um documento que comprova dado de dentro dele, no envio e na análise.</summary>
public sealed class DadoDeGrupoComprovadoNaRetificacaoTests
{
    private const string NomeDaPessoa = "NOME_DA_PESSOA";
    private const string ForaDosFormularios = "DADO_AUSENTE";

    [Fact]
    public async Task Retificar_DocumentoComprovaDadoDoGrupo_AceitaEColetaODadoUmaVez()
    {
        CenarioDasExigenciasNaRetificacao cenario = Cenario("PESSOAL");
        JsonObject enviado = ComGrupoEDocumento(cenario, NomeDaPessoa);

        AnaliseDaRetificacaoDto analise = await cenario.AnalisarAsync(enviado);
        Result resultado = await cenario.RetificarAsync(enviado);

        analise.Errors.Should().BeEmpty(string.Join("; ", analise.Errors.Select(static e => $"{e.Field}: {e.Error.Message}")));
        resultado.IsSuccess.Should().BeTrue(string.Join("; ", resultado.Errors.Select(static e => $"{e.Field}: {e.Error.Message}")));
        DadoColetado campo = cenario.Processo.Campos.Should().ContainSingle(static c => c.DadoCodigo == NomeDaPessoa).Which;
        cenario.Processo.GruposColetados.Single().Subitens.Single().Should().BeSameAs(campo);
        cenario.Processo.DadosColetados.Should().NotContain(static d => d.DadoCodigo == NomeDaPessoa);
    }

    [Fact]
    public async Task Retificar_DocumentoComprovaDadoForaDosFormularios_RecusaNoDado()
    {
        CenarioDasExigenciasNaRetificacao cenario = Cenario("PESSOAL");

        await ConferirRecusaAsync(cenario, ComGrupoEDocumento(cenario, ForaDosFormularios),
            "/documentosExigidos/exigencias/1/dadosComprovados/0", DocumentoExigido.DadoComprovadoForaDoProcesso);
    }

    [Fact]
    public async Task Retificar_DocumentoMenosProtegidoQueODadoDoGrupo_Recusa()
    {
        CenarioDasExigenciasNaRetificacao cenario = Cenario("SENSIVEL");

        await ConferirRecusaAsync(cenario, ComGrupoEDocumento(cenario, NomeDaPessoa),
            "/documentosExigidos/exigencias/1", ProcessoSeletivoErrorCodes.ExigenciaMenosProtegidaQueDadoComprovado);
    }

    [Fact]
    public async Task Retificar_DadoDoGrupoComProtecaoPendente_RecusaMesmoSemDocumento()
    {
        CenarioDasExigenciasNaRetificacao cenario = Cenario("PESSOAL", aprovado: false);
        JsonObject enviado = (JsonObject)cenario.Documento.DeepClone();
        IncluirFormularioComGrupo(enviado);

        await ConferirRecusaAsync(cenario, enviado, null, ProcessoSeletivoErrorCodes.DadoComProtecaoPendente);
    }

    private static async Task ConferirRecusaAsync(CenarioDasExigenciasNaRetificacao cenario, JsonObject enviado, string? campo, string codigo)
    {
        AnaliseDaRetificacaoDto analise = await cenario.AnalisarAsync(enviado);
        Result resultado = await cenario.RetificarAsync(enviado);

        analise.Errors.Select(static e => (e.Field, e.Error.Code)).Should().Contain((campo, codigo));
        resultado.Errors.Select(static e => (e.Field, e.Error.Code)).Should().Contain((campo, codigo));
        await cenario.Servicos.UnitOfWork.DidNotReceiveWithAnyArgs().SalvarAlteracoesAsync(default);
    }

    private static CenarioDasExigenciasNaRetificacao Cenario(string protecaoDoDado, bool aprovado = true)
    {
        CenarioDasExigenciasNaRetificacao cenario = CenarioDasExigenciasNaRetificacao.Criar(chaves: [CenarioDasExigenciasNaRetificacao.ChaveDaPublicada]);
        IReadOnlyList<DadoCandidatoView> dados = CatalogoDoConjuntoBasico.Com(Dados(protecaoDoDado, aprovado));
        IDadoCandidatoReader catalogo = Substitute.For<IDadoCandidatoReader>();
        catalogo.ListarAsync(Arg.Any<CancellationToken>()).Returns(dados);
        cenario.Servicos.ComCatalogoDeDados(catalogo);
        cenario.Servicos.CadastrosDaRetificacao.DadosDoCandidato.ListarAsync(Arg.Any<CancellationToken>()).Returns(dados);
        return cenario;
    }

    private static DadoCandidatoView[] Dados(string protecao, bool aprovado)
    {
        DadoCandidatoView modelo = DadoCitadoDeTeste.DadoDoCatalogo(TipoDoDado.SimOuNao, protecao) with { PontoResolucao = "INSCRICAO" };
        DadoCandidatoView nome = modelo with
        {
            Id = Guid.CreateVersion7(),
            Codigo = NomeDaPessoa,
            Binding = $"CAMPO_FORMULARIO:{NomeDaPessoa}",
            Escopo = CodigoComRotulo<EscopoDado>.De(CatalogoDe<EscopoDado>.Obter("MEMBRO_GRUPO")),
            ProtecaoAprovada = aprovado,
        };
        return [nome, modelo with { Id = Guid.CreateVersion7(), Codigo = ForaDosFormularios, Binding = $"CAMPO_FORMULARIO:{ForaDosFormularios}" }];
    }

    private static JsonObject ComGrupoEDocumento(CenarioDasExigenciasNaRetificacao cenario, string dadoComprovado)
    {
        JsonObject enviado = (JsonObject)cenario.Documento.DeepClone();
        IncluirFormularioComGrupo(enviado);
        CenarioDasExigenciasNaRetificacao.IncluirSemArquivoDeclarado(enviado, 1, "comprovante_da_familia", "LAUDO_MEDICO");
        enviado["documentosExigidos"]!["exigencias"]![1]!["dadosComprovados"] = new JsonArray(dadoComprovado);
        return enviado;
    }

    private static void IncluirFormularioComGrupo(JsonObject enviado)
    {
        JsonObject formulario = JsonNode.Parse("""
            {"codigo":"ZZZ_FAMILIA","obrigatorio":true,"titulo":"Família",
             "paginas":[{"codigo":"DADOS","tipo":"SECAO","titulo":"Dados"},{"codigo":"REVISAO","tipo":"BLOCO","bloco":"REVISAO_E_ACEITE","titulo":"Revisão"}],
             "grupos":[{"codigo":"PESSOAS_DA_FAMILIA","paginaCodigo":"DADOS","ordem":0,"rotulo":"Pessoas da família","minimo":0,"maximo":5,"incluiCandidato":false,
               "obrigatoriedade":{"tipo":"NUNCA"},"subitens":[{"codigoDoDado":"NOME_DA_PESSOA","ordem":0,"rotulo":"Nome","obrigatoriedade":{"tipo":"SEMPRE"}}]}]}
            """)!.AsObject();
        formulario["faseChave"] = enviado["cronograma"]!["fases"]![0]!["chave"]!.DeepClone();
        enviado["formularios"]!.AsArray().Add(formulario);
    }
}
