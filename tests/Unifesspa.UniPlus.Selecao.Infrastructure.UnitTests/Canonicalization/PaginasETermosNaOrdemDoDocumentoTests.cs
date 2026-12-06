namespace Unifesspa.UniPlus.Selecao.Infrastructure.UnitTests.Canonicalization;

using System.Text.Json.Nodes;

using AwesomeAssertions;

using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Regras.ValueObjects;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Formularios;
using Unifesspa.UniPlus.Selecao.Infrastructure.Canonicalization;
using Unifesspa.UniPlus.Selecao.Infrastructure.UnitTests.Conferencias;
using Unifesspa.UniPlus.Selecao.Infrastructure.UnitTests.TestSupport;
using Unifesspa.UniPlus.Testes.Compartilhado;

/// <summary>
/// Na exportação do processo, as páginas e os termos de cada formulário saem na ordem do campo <c>ordem</c>, mesmo quando
/// foram declarados em outra sequência.
/// </summary>
public sealed class PaginasETermosNaOrdemDoDocumentoTests
{
    [Fact(DisplayName = "Páginas e termos declarados fora de ordem saem na ordem crescente de ordem")]
    public void SerializarFormularios_PaginasETermosForaDeOrdem_SaemPelaOrdem()
    {
        ProcessoSeletivo processo = ExemploDeConfiguracao.Entrada().Processo;
        CodigoDoFormulario formulario = CodigoDoFormulario.Criar("HABILITACAO").Value!;
        processo.DefinirFormulario(new FormularioDeclarado(formulario, null, true), null, PaginasForaDeOrdem(), itensDaCriacao: null, new(null, null), Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Dados.CatalogoDosDadosCitados.Vazio, Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Coleta.PosicoesEnviadas.DasPaginasEnviadas([.. (PaginasForaDeOrdem()).Select(static pagina => pagina.Codigo)])).IsSuccess.Should().BeTrue();
        processo.DefinirTermosDoFormulario(formulario, [Termo("TERCEIRO", 3), Termo("PRIMEIRO", 1), Termo("SEGUNDO", 2)], Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Dados.CatalogoDosDadosCitados.Vazio)
            .IsSuccess.Should().BeTrue();

        JsonObject exportado = SerializacaoDosFormularios.SerializarFormularios(processo)
            .Single(static f => f!["codigo"]!.GetValue<string>() == "HABILITACAO")!.AsObject();

        Codigos(exportado["paginas"]!.AsArray()).Should().Equal("DADOS", "RENDA", "REVISAO");
        Codigos(exportado["termos"]!.AsArray()).Should().Equal("PRIMEIRO", "SEGUNDO", "TERCEIRO");
    }

    private static string[] Codigos(JsonArray itens) => [.. itens.Select(static i => i!["codigo"]!.GetValue<string>())];

    private static PaginaDoFormulario[] PaginasForaDeOrdem() =>
    [
        PaginaDoFormulario.Criar(new PaginaEstrutura("REVISAO", 2, TipoPaginaFormulario.Bloco, BlocoSistema.RevisaoEAceite), "Revisão e aceite", null, null).Value!,
        PaginaDoFormulario.Criar(new PaginaEstrutura("DADOS", 0, TipoPaginaFormulario.Secao, null), "Dados", null, null).Value!,
        PaginaDoFormulario.Criar(new PaginaEstrutura("RENDA", 1, TipoPaginaFormulario.Secao, null), "Renda", null, null).Value!,
    ];

    private static TermoExigidoFormulario Termo(string codigo, int ordem) =>
        TermoExigidoFormulario.Criar(
            codigo,
            ordem,
            new VersaoTermoEscolhida(Guid.NewGuid(), Guid.NewGuid(), "CATALOGO", 1, new ConteudoDaVersaoDoTermo("Termo fictício", "Texto fictício", "Base fictícia", "hash fictício")),
            null,
            Obrigatoriedade.Sempre).Value!;
}
