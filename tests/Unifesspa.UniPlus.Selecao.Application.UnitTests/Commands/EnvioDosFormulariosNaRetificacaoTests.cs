namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands;

using System.Text.Json.Nodes;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Commands.ProcessosSeletivos;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.TestSupport;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Formularios;
using Unifesspa.UniPlus.Selecao.Domain.UnitTests.Cenarios;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

public sealed class EnvioDosFormulariosNaRetificacaoTests
{
    [Theory]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, null)]
    [InlineData(false, null)]
    public async Task Retificar_OpcaoAlterada_GravaNovaVersao(bool anterior, bool? enviado)
    {
        ProcessoSeletivo processo = Processo(anterior);
        FormularioProcesso retirado = processo.Formularios.Single(f => f.Codigo.Valor == "RETIRADO");
        CenarioDeRetificacaoPublicada cenario = CenarioDeRetificacaoPublicada.DaVersaoPublicada(processo, PublicacaoDeTeste.Publicar(processo));
        cenario.ComConfiguracaoPublicadaDe(Processo(anterior));
        JsonObject baseDoDocumento = Documento(anterior, anterior, true);
        JsonObject documento = Documento(enviado, anterior, false);
        RetificarProcessoSeletivoCommand comando = new(processo.Id, PrecondicaoIfMatch.Curinga, documento.ToJsonString(), "Correção",
            new EditalDeclarado("001/2026-R1", null, null, Guid.CreateVersion7(), null), PublicacaoDeTeste.NovoAto());
        (Result resposta, _) = await cenario.Servicos.RetificarAsync(comando, EsquemaDoDocumentoDeTeste.ComFasesEEtapasPorChave(), baseDoDocumento);
        resposta.IsSuccess.Should().BeTrue(string.Join(", ", resposta.Errors.Select(e => e.Error.Message)));
        cenario.EntradaCanonicalizada!.Processo.Formularios.Single(f => f.Codigo.Valor == "ALTERADO").PermiteEnviarComOCadastroEmAnalise.Should().Be(enviado);
        cenario.EntradaCanonicalizada.Processo.Formularios.Single(f => f.Codigo.Valor == "IGUAL").PermiteEnviarComOCadastroEmAnalise.Should().Be(anterior);
        retirado.PermiteEnviarComOCadastroEmAnalise.Should().Be(anterior);
    }

    private static ProcessoSeletivo Processo(bool valor)
    {
        ProcessoSeletivo processo = PublicacaoDeTeste.NovoProcessoConforme();
        processo.RemoverFormulario(FormularioDeTeste.DaInscricao(processo).Codigo, FormularioDeTeste.CatalogoDeTeste).IsSuccess.Should().BeTrue();
        foreach (string codigo in new[] { "ALTERADO", "IGUAL", "RETIRADO" })
        {
            FormularioDeclarado declarado = new(CodigoDoFormulario.Criar(codigo).Value!, processo.CronogramaFases.Single().Id, codigo == "IGUAL");
            processo.DefinirFormulario(declarado, null, FormularioDeTeste.Paginas(), null, new(null, null), FormularioDeTeste.CatalogoDeTeste).IsSuccess.Should().BeTrue();
            processo.Formularios.Single(f => f.Codigo.Valor == codigo).DeclararEnvioComOCadastroEmAnalise(valor);
        }
        return processo;
    }

    private static JsonObject Documento(bool? alterado, bool anterior, bool incluirRetirado)
    {
        JsonObject primeiro = Formulario("ALTERADO", alterado);
        JsonObject igual = Formulario("IGUAL", anterior);
        JsonArray formularios = new(primeiro, igual);
        if (incluirRetirado) formularios.Add(Formulario("RETIRADO", alterado));
        formularios.Add(new JsonObject { ["codigo"] = HomologacaoDasInscricoesDeTeste.FormularioDoRecurso });
        return new JsonObject { ["formularios"] = formularios };
    }

    private static JsonObject Formulario(string codigo, bool? valor)
    {
        JsonObject formulario = JsonNode.Parse($$"""{"codigo":"{{codigo}}","faseChave":"fase","obrigatorio":false,"titulo":"Formulário","paginas":[{"codigo":"DADOS","tipo":"SECAO","titulo":"Dados"},{"codigo":"REVISAO","tipo":"BLOCO","bloco":"REVISAO_E_ACEITE","titulo":"Revisão"}],"itens":[]}""")!.AsObject();
        formulario["obrigatorio"] = codigo == "IGUAL";
        if (valor.HasValue) formulario["permiteEnviarComOCadastroEmAnalise"] = valor.Value;
        return formulario;
    }
}
