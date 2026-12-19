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

public sealed class FormulariosCombinadosNaRetificacaoTests
{
    [Fact]
    public async Task Retificar_InclusaoRetiradaEMudancaAceitas_ExportaFormulariosNaOrdem()
    {
        CenarioDeRetificacaoPublicada cenario = CenarioPublicado();
        JsonObject anterior = Documento("AAA", "BBB", "CCC");
        JsonObject enviado = Documento("BBB", "CCC", "NOVO");
        enviado["formularios"]![0]!["obrigatorio"] = true;
        enviado["formularios"]![3]!["permiteEnviarComOCadastroEmAnalise"] = false;
        RetificarProcessoSeletivoCommand comando = new(cenario.Processo.Id, PrecondicaoIfMatch.Curinga, enviado.ToJsonString(), "Correção",
            new EditalDeclarado("001/2026-R1", null, null, Guid.CreateVersion7(), null), PublicacaoDeTeste.NovoAto());
        (Result resposta, _) = await cenario.Servicos.RetificarAsync(comando, EsquemaDoDocumentoDeTeste.ComFasesEEtapasPorChave(), anterior);
        resposta.IsSuccess.Should().BeTrue(string.Join(", ", resposta.Errors.Select(e => e.Error.Message)));
        cenario.EntradaCanonicalizada.Should().NotBeNull();
        cenario.EntradaCanonicalizada!.OrdemDosFormularios!.Select(c => c.Valor).Should().Equal("BBB", "CCC", HomologacaoDasInscricoesDeTeste.FormularioDoRecurso, "NOVO");
        cenario.EntradaCanonicalizada.Processo.Formularios.Select(f => f.Codigo.Valor).Should().BeEquivalentTo("BBB", "CCC", "NOVO", HomologacaoDasInscricoesDeTeste.FormularioDoRecurso);
        cenario.EntradaCanonicalizada.Processo.Formularios.Single(f => f.Codigo.Valor == "BBB").Obrigatorio.Should().BeTrue();
        cenario.EntradaCanonicalizada.Processo.Formularios.Single(f => f.Codigo.Valor == "NOVO").PermiteEnviarComOCadastroEmAnalise.Should().Be(false);
    }

    private static CenarioDeRetificacaoPublicada CenarioPublicado()
    {
        ProcessoSeletivo processo = ProcessoComFormularios();
        CenarioDeRetificacaoPublicada cenario = CenarioDeRetificacaoPublicada.DaVersaoPublicada(processo, PublicacaoDeTeste.Publicar(processo));
        cenario.ComConfiguracaoPublicadaDe(ProcessoComFormularios());
        return cenario;
    }

    private static ProcessoSeletivo ProcessoComFormularios()
    {
        ProcessoSeletivo processo = PublicacaoDeTeste.NovoProcessoConforme();
        processo.RemoverFormulario(FormularioDeTeste.DaInscricao(processo).Codigo, FormularioDeTeste.CatalogoDeTeste).IsSuccess.Should().BeTrue();
        foreach (string codigo in new[] { "AAA", "BBB", "CCC" })
        {
            FormularioDeclarado declarado = new(CodigoDoFormulario.Criar(codigo).Value!, processo.CronogramaFases.Single().Id, codigo == "CCC");
            processo.DefinirFormulario(declarado, null, FormularioDeTeste.Paginas(), null, new(null, null), FormularioDeTeste.CatalogoDeTeste).IsSuccess.Should().BeTrue();
        }
        return processo;
    }

    private static JsonObject Documento(params string[] codigos)
    {
        JsonArray formularios = new([.. codigos.Select(c => JsonNode.Parse($$"""{"codigo":"{{c}}","faseChave":"fase","obrigatorio":{{(c == "CCC" ? "true" : "false")}},"titulo":"Formulário","paginas":[{"codigo":"DADOS","tipo":"SECAO","titulo":"Dados"},{"codigo":"REVISAO","tipo":"BLOCO","bloco":"REVISAO_E_ACEITE","titulo":"Revisão"}],"itens":[]}"""))]);
        int posicao = Array.IndexOf(codigos, "NOVO");
        formularios.Insert(posicao < 0 ? formularios.Count : posicao, new JsonObject { ["codigo"] = HomologacaoDasInscricoesDeTeste.FormularioDoRecurso });
        return new JsonObject { ["formularios"] = formularios };
    }
}
