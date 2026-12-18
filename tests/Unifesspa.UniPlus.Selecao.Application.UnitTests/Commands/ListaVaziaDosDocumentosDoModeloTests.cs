namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands;

using System.Text.Json;

using AwesomeAssertions;

using Unifesspa.UniPlus.Application.Abstractions.Respostas;
using Unifesspa.UniPlus.Configuracao.Contracts;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Entradas;
using Unifesspa.UniPlus.Regras.ValueObjects;
using Unifesspa.UniPlus.Selecao.Application.Commands.ProcessosSeletivos;
using Unifesspa.UniPlus.Selecao.Domain.Enums;

using static Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands.CenarioDaAplicacaoDoModeloDeFormulario;

public sealed class ListaVaziaDosDocumentosDoModeloTests
{
    [Fact]
    public async Task Aplicar_CondicaoGravadaComListaVazia_CopiaParaOProcesso()
    {
        CenarioDaAplicacaoDoModeloDeFormulario cenario = new();
        cenario.FaseDoCronograma("INSCRICAO");
        cenario.DeclararAtendimentoEspecializado();
        cenario.Ofertar(Ofertada("AC", NaturezaLegalModalidade.Ampla, PredicadoDnf.SemClausula));
        DocumentoExigidoDoModeloInput documento = DocumentoDoModelo("LAUDO_MEDICO", "PCD") with
        { Quando = [[new CondicaoPrecondicaoInput("CONDICAO_ATENDIMENTO", "NENHUM_DE", JsonSerializer.SerializeToElement(Array.Empty<string>()))]] };
        Result<AplicacaoDeModeloDto> resultado = await cenario.AplicarAsync(ModeloComDocumentos(documento));
        resultado.IsSuccess.Should().BeTrue(string.Join("; ", resultado.Errors.Select(static e => e.Error.Message)));
        cenario.Processo.DocumentosExigidos.Single().Condicoes.Single().Valor.GetArrayLength().Should().Be(0);
    }
}
