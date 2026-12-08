namespace Unifesspa.UniPlus.Configuracao.Application.UnitTests.Commands;

using System.Text.Json;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Configuracao.Application.Commands.ModelosFormulario;
using Unifesspa.UniPlus.Configuracao.Domain.Entities;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Entradas;
using Unifesspa.UniPlus.Regras.Errors;

using static Unifesspa.UniPlus.Configuracao.Application.UnitTests.Commands.CenarioDoHandlerDoModelo;

public sealed class ImpedimentoEmItemRecusadoTests
{
    [Fact]
    public async Task Criar_TipoInvalidoEImpedimentoForaDaInscricao_DevolveAmbasAsRecusas()
    {
        CenarioDoHandlerDoModelo cenario = new();
        DadoColetadoInput item = Montar("CERTIFICADO", 0, "INVALIDO")
            .ComImpedimento(new ImpedimentoInput(Quando("CERTIFICADO", true), "Mensagem"))
            .Construir();
        Result<Guid> resultado = await cenario.CriarAsync(Conteudo(item));
        resultado.Errors.Select(static e => (e.Field, e.Error.Code)).Should().Equal(
            ("conteudo.itens[0].apresentacao.tipoDeCampo", ItemFormularioErrorCodes.TipoDeCampoInvalido),
            ("conteudo.itens[0].regras.impedimento", ItemFormularioErrorCodes.ImpedimentoForaDaInscricao));
        await cenario.Repository.DidNotReceive().AdicionarAsync(Arg.Any<ModeloFormulario>(), Arg.Any<CancellationToken>());
    }
    [Fact]
    public void Ler_CondicaoRecusadaEmCampoDeTexto_DevolveTodasAsRecusas()
    {
        CondicaoPrecondicaoInput condicao = new("OBSERVACAO", "INVALIDO", JsonSerializer.SerializeToElement("valor"));
        DadoColetadoInput item = Montar("OBSERVACAO", 0, "TEXTO")
            .ComImpedimento(new ImpedimentoInput([[condicao]], "")).Construir();
        LeituraDoConteudo leitura = new(new Dictionary<string, string>(StringComparer.Ordinal) { ["OBSERVACAO"] = "LIVRE" });
        leitura.Ler(Conteudo(item));
        leitura.Recusas.Select(static e => (e.Field, e.Error.Code)).Should().Equal(
            ("itens[0].regras.impedimento.quando[0][0].operador", "CondicaoDnf.OperadorInvalido"),
            ("itens[0].regras.impedimento", ItemFormularioErrorCodes.ImpedimentoNaoCabeNoCampo),
            ("itens[0].regras.impedimento.mensagem", ItemFormularioErrorCodes.ImpedimentoMensagemInvalida));
    }
    [Fact]
    public async Task Criar_ItemAnteriorRecusado_ConservaPosicaoDoImpedimento()
    {
        CenarioDoHandlerDoModelo cenario = new();
        DadoColetadoInput primeiro = Montar("CERTIFICADO", 0, "INVALIDO").Construir();
        DadoColetadoInput segundo = Montar("CERTIFICADO", 1)
            .ComImpedimento(new ImpedimentoInput(Quando("CERTIFICADO", true), "Mensagem")).Construir();
        Result<Guid> resultado = await cenario.CriarAsync(Conteudo(primeiro, segundo));
        resultado.Errors.Select(static e => (e.Field, e.Error.Code)).Should().Equal(
            ("conteudo.itens[0].apresentacao.tipoDeCampo", ItemFormularioErrorCodes.TipoDeCampoInvalido),
            ("conteudo.itens[1].regras.impedimento", ItemFormularioErrorCodes.ImpedimentoForaDaInscricao));
        await cenario.Repository.DidNotReceive().AdicionarAsync(Arg.Any<ModeloFormulario>(), Arg.Any<CancellationToken>());
    }
}
