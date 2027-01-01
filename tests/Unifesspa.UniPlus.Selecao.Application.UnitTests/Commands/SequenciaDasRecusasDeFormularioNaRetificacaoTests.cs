namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands;

using System.Text.Json;
using System.Text.Json.Nodes;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Authorization.Abstractions;
using Unifesspa.UniPlus.Authorization.Contracts;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Commands.ProcessosSeletivos;
using Unifesspa.UniPlus.Selecao.Application.Queries.ProcessosSeletivos.Retificacao;
using Unifesspa.UniPlus.Selecao.Application.Services.Retificacao;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.TestSupport;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Formularios;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Retificacao;
using Unifesspa.UniPlus.Selecao.Domain.UnitTests.Cenarios;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Infrastructure.DocumentoDaConfiguracao;
using Unifesspa.UniPlus.Testes.Compartilhado;

public sealed class SequenciaDasRecusasDeFormularioNaRetificacaoTests
{
    [Fact]
    public async Task Retificar_FormulariosExigenciaEMotivoRecusados_PreservaSequenciaNaAnaliseENoEnvio()
    {
        CenarioDasExigenciasNaRetificacao cenario = CenarioDasExigenciasNaRetificacao.Criar(preparar: PrepararFormularios);
        cenario.ConcluirFase();
        cenario.Servicos.CadastrosDaRetificacao.Motivos.ListarPorCodigosAsync(default!, default).ReturnsForAnyArgs(
            [MotivosDaHomologacaoDeTeste.NovaOrigem("SEM_NOTA")]);
        JsonObject enviado = DocumentoEnviado(cenario.Documento);
        ConferirBase(cenario, enviado);
        RetificarProcessoSeletivoCommand comando = new(cenario.Processo.Id, PrecondicaoIfMatch.Curinga, enviado.ToJsonString(), "Correção",
            new EditalDeclarado("001/2026-R1", null, null, Guid.CreateVersion7(), null), PublicacaoDeTeste.NovoAto());
        var esquema = new EsquemaDoDocumentoDaConfiguracao();
        (Result resultado, _) = await cenario.Servicos.RetificarAsync(comando, esquema, cenario.Documento);
        ConferirResposta(resultado, cenario.Documento);
        Result<AnaliseDaRetificacaoDto> analise = await AnalisarAsync(cenario, comando, esquema);
        analise.IsSuccess.Should().BeTrue();
        analise.Value!.Errors.Select(static e => (e.Field, e.Error.Code)).Should().Equal(Esperadas());
    }

    private static void ConferirResposta(Result resultado, JsonObject anterior)
    {
        resultado.Errors.Select(static e => (e.Field, e.Error.Code)).Should().Equal(Esperadas());
        string primeiro = anterior["formularios"]![1]!["codigo"]!.GetValue<string>();
        string segundo = anterior["formularios"]![2]!["codigo"]!.GetValue<string>();
        resultado.Errors.Where(static e => e.Field == "/formularios" && e.Error.Code == RetificacaoErrorCodes.AlteracaoAindaNaoAceita)
            .Select(static e => e.Error.Message).Skip(1).Should().Equal(
                $"O formulário '{primeiro}' é obrigatório e não pode ser retirado; só o facultativo pode.",
                $"O formulário '{segundo}' é obrigatório e não pode ser retirado; só o facultativo pode.");
    }

    private static void ConferirBase(CenarioDasExigenciasNaRetificacao cenario, JsonObject enviado)
    {
        string codigo = enviado["formularios"]![1]!["codigo"]!.GetValue<string>();
        cenario.Processo.Declaracao().Coleta.FormulariosDeclarados.Single(f => f.Codigo.Valor == codigo).Obrigatorio.Should().BeTrue();
        cenario.Documento["formularios"]!.AsArray().Single(f => f!["codigo"]!.GetValue<string>() == codigo)!["obrigatorio"]!.GetValue<bool>().Should().BeTrue();
        AlteracoesDoDocumento alteracoes = DiferencasDoDocumento.Entre(cenario.Documento, enviado, new EsquemaDoDocumentoDaConfiguracao().Forma, PartesJaPublicadas.Nenhuma);
        alteracoes.Itens.Should().Contain(a => a.Ponteiro == "/formularios/1/obrigatorio" && a.Chave == codigo && a.Bloco == "/formularios");
        AlteracoesAceitasNaRetificacao.Conferir(alteracoes, null, cenario.Processo.Declaracao().Coleta.FormulariosDeclarados)
            .Select(static r => r.Field).Should().Equal("/documentosExigidos/exigencias/0/obrigatorio", "/formularios/0",
                "/formularios/1/obrigatorio", "/formularios", "/formularios", "/formularios");
    }

    private static void PrepararFormularios(ProcessoSeletivo processo)
    {
        processo.RemoverFormulario(FormularioDeTeste.DaInscricao(processo).Codigo, FormularioDeTeste.CatalogoDeTeste).IsSuccess.Should().BeTrue();
        foreach (string codigo in new[] { "AAA", "BBB", "CCC", "DDD", FormularioDeTeste.CodigoDoPapel(PapelDoFormularioDeTeste.Inscricao).Valor })
        {
            FormularioDeclarado formulario = new(CodigoDoFormulario.Criar(codigo).Value!, processo.CronogramaFases.Single().Id, true);
            processo.DefinirFormulario(formulario, null, FormularioDeTeste.Paginas(), null, new(null, null), FormularioDeTeste.CatalogoDeTeste).IsSuccess.Should().BeTrue();
        }
    }

    private static JsonObject DocumentoEnviado(JsonObject anterior)
    {
        JsonObject enviado = (JsonObject)anterior.DeepClone();
        AlterarFormularios(enviado["formularios"]!.AsArray());
        enviado["formularios"]!.AsArray().Add(anterior["formularios"]!.AsArray().Single(f => f!["codigo"]!.GetValue<string>() == HomologacaoDasInscricoesDeTeste.FormularioDoRecurso)!.DeepClone());
        enviado["documentosExigidos"]!["exigencias"]![0]!["obrigatorio"] = false;
        enviado["motivosDeDecisao"] = new JsonArray(new JsonObject
        {
            ["faseChave"] = enviado["cronograma"]!["fases"]![0]!["chave"]!.DeepClone(),
            ["tipoDeDecisaoCodigo"] = "HOMOLOGACAO_DAS_INSCRICOES",
            ["codigo"] = "SEM_NOTA",
        });
        return enviado;
    }

    private static void AlterarFormularios(JsonArray formularios)
    {
        JsonNode original = formularios[0]!.DeepClone();
        JsonNode novo = formularios[1]!.DeepClone();
        JsonNode terceiro = formularios[3]!.DeepClone();
        JsonNode quarto = formularios[4]!.DeepClone();
        novo["codigo"] = "NOVO";
        novo["itens"] = new JsonArray();
        novo["grupos"] = new JsonArray();
        quarto["obrigatorio"] = false;
        formularios.Clear();
        formularios.Add(novo);
        formularios.Add(quarto);
        formularios.Add(terceiro);
        formularios.Add(original);
    }

    private static (string?, string)[] Esperadas() =>
    [
        ("/documentosExigidos/exigencias/0/obrigatorio", RetificacaoErrorCodes.AlteracaoAindaNaoAceita),
        ("/formularios/0", RetificacaoErrorCodes.AlteracaoAindaNaoAceita),
        ("/formularios/1/obrigatorio", RetificacaoErrorCodes.AlteracaoAindaNaoAceita),
        ("/formularios", RetificacaoErrorCodes.AlteracaoAindaNaoAceita),
        ("/formularios", RetificacaoErrorCodes.AlteracaoAindaNaoAceita),
        ("/formularios", RetificacaoErrorCodes.AlteracaoAindaNaoAceita),
        ("/formularios/0", RetificacaoErrorCodes.FaseConcluidaAlterada),
        ("/formularios/1/obrigatorio", RetificacaoErrorCodes.FaseConcluidaAlterada),
        ("/formularios", RetificacaoErrorCodes.FaseConcluidaAlterada),
        ("/formularios", RetificacaoErrorCodes.FaseConcluidaAlterada),
        ("/documentosExigidos/exigencias/0/obrigatorio", RetificacaoErrorCodes.FaseConcluidaAlterada),
        ("/motivosDeDecisao/0/justificativaDaInclusao", MotivoDeDecisaoErrorCodes.JustificativaObrigatoria),
    ];

    private static Task<Result<AnaliseDaRetificacaoDto>> AnalisarAsync(CenarioDasExigenciasNaRetificacao cenario,
        RetificarProcessoSeletivoCommand comando, EsquemaDoDocumentoDaConfiguracao esquema)
    {
        ServicosDoCongelamentoDeTeste servicos = cenario.Servicos;
        servicos.Repositorio.ObterComConfiguracaoAsync(cenario.Processo.Id, Arg.Any<CancellationToken>()).Returns(cenario.Processo);
        IVerificadorDeAcesso acesso = Substitute.For<IVerificadorDeAcesso>();
        acesso.ExigirAsync(default!, default, default).ReturnsForAnyArgs(ResultadoDoAcesso.Permitido);
        ConferenciaDaAnaliseDaRetificacao conferencia = new(servicos.Comparacao, servicos.LeituraDoInstante(), servicos.AtoEDocumento(), servicos.Repositorio, servicos.Aplicacao(), servicos.Conferencia(), servicos.AssinantesDasFasesNaAnalise());
        AnaliseDaRetificacao analise = new(servicos.Repositorio, acesso, servicos.UnitOfWork, servicos.LeituraDoPedido(esquema), servicos.LeituraDaBase(), conferencia);
        AnalisarRetificacaoQuery consulta = new(comando.ProcessoSeletivoId, comando.Precondicao, JsonSerializer.Deserialize<JsonElement>(comando.Configuracao!),
            comando.CiclosNovos, comando.Edital.PeriodoInscricaoInicio, comando.Edital.PeriodoInscricaoFim, comando.Ato!.TipoAtoCodigo);
        return analise.AnalisarAsync(consulta, CancellationToken.None);
    }
}
