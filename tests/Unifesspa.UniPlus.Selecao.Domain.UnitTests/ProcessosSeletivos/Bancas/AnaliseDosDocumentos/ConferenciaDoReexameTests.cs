namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.Bancas.AnaliseDosDocumentos;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas.AnaliseDosDocumentos;

public sealed class ConferenciaDoReexameTests
{
    [Fact]
    public void Conferir_RecusasEmPosicoesDiferentes_DevolvePorRegraEPosicao()
    {
        ItemDaAnalise primeiro = Item();
        ItemDaAnalise segundo = Item();
        Guid desconhecido = Guid.CreateVersion7();
        Guid foraDaLeitura = Guid.CreateVersion7();
        DateOnly data = new(2030, 1, 1);
        Result<IReadOnlyList<DecisaoConferida>> resultado = ConferenciaDoReexame.Conferir([
            new(segundo.ItemId, "NAO_ACEITO", null, null, null, data, null),
            new(primeiro.ItemId, "TALVEZ", Guid.CreateVersion7(), null, null, data, null),
            new(segundo.ItemId, "ACEITO", null, "Justificativa", null, null, null),
            new(desconhecido, "ACEITO", null, null, null, data, null),
        ], [primeiro, segundo], [primeiro.ItemId], [foraDaLeitura], []);

        resultado.Errors.Select(static erro => (erro.Field, erro.Error.Code, erro.Identificadores!.Single()))
            .Should().Equal(Recusas(primeiro.ItemId, segundo.ItemId, desconhecido, foraDaLeitura));
    }

    private static ItemDaAnalise Item() =>
        new(Guid.CreateVersion7(), Guid.CreateVersion7(), null, Apresentado: false, PedeDataDeEmissao: false, PedeDataDeVencimento: false);

    private static (string?, string, IdentificadorDoItem)[] Recusas(Guid primeiro, Guid segundo, Guid desconhecido, Guid foraDaLeitura) =>
    [
        ("itens[2].itemId", ParecerDaBancaErrorCodes.ItemRepetido, Identificar(segundo)),
        ("itens[3].itemId", ParecerDaBancaErrorCodes.ItemDesconhecido, Identificar(desconhecido)),
        ("itens[1].resultado", ParecerDaBancaErrorCodes.ResultadoInvalido, Identificar(primeiro)),
        ("itens[0].motivoId", CodigosDeValidacao.Obrigatorio, Identificar(segundo)),
        ("itens[1].motivoId", ParecerDaBancaErrorCodes.MotivoInvalido, Identificar(primeiro)),
        ("itens[2]", ParecerDaBancaErrorCodes.ItemAceitoComFundamentacao, Identificar(segundo)),
        ("itens[0].texto", CodigosDeValidacao.Obrigatorio, Identificar(segundo)),
        ("itens[0].dataDeEmissao", ParecerDaBancaErrorCodes.DataNaoExigida, Identificar(segundo)),
        ("itens[1].dataDeEmissao", ParecerDaBancaErrorCodes.DataNaoExigida, Identificar(primeiro)),
        ("itens", ParecerDaBancaErrorCodes.ItemSemAcesso, Identificar(primeiro)),
        ("itens", ParecerDaBancaErrorCodes.ItemSemAcesso, Identificar(foraDaLeitura)),
    ];

    private static IdentificadorDoItem Identificar(Guid itemId) => new("itens", $"{itemId:D}");
}
