namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Services.DocumentosDoResultado;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.Queries;
using Unifesspa.UniPlus.Selecao.Domain.Entities;

public sealed class RecebimentoDoAssinadoSemCalculoTests
{
    [Fact(DisplayName = "O resultado publicado sem cálculo aceita o recebimento do arquivo assinado")]
    public async Task Receber_ResultadoPublicadoSemCalculo_Aceita()
    {
        CenarioDoDocumentoDoResultado cenario = await CenarioDoDocumentoDoResultado.CriarAsync();
        cenario.Concluir();
        cenario.Relogio.SetUtcNow(CenarioDoDocumentoDoResultado.PedidoEm.AddHours(1));
        cenario.PublicarOResultadoSemCalculo();
        ArquivoDoResultado arquivo = cenario.Documento.Arquivos[0];
        DocumentoAPublicar gerado = cenario.ArquivosGerados.Single(item => item.Id == arquivo.DocumentoAPublicarId);

        // Publicação sem cálculo não saiu de um cálculo do sistema: o documento ainda pode ser pedido para o item, e o
        // recebimento do assinado segue a mesma regra do pedido. Só o item publicado com cálculo recusa.
        DomainError? recusa = await cenario.DoItem().RecusaDoRecebimentoAsync(
            cenario.ProcessoId, cenario.Item, new PdfParaAssinar(cenario.Documento, arquivo, gerado), CancellationToken.None);

        recusa.Should().BeNull();
    }
}
