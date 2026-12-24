namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.TestSupport;

using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas.AnaliseDosDocumentos;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>Um parecer fictício de um só documento aceito, para pôr o cadastro na situação concluída.</summary>
internal static class ParecerDaBancaDeTeste
{
    internal static void Concluir(AvaliacaoDaConvocacao avaliacao, DesignacaoNaBanca designacao, DateTimeOffset instante)
    {
        Guid motivoId = Guid.CreateVersion7();
        ItensDaAnalise itens = ItensDaAnaliseDeTeste.ComUmDocumento(Guid.CreateVersion7(), avaliacao.Id);
        ParecerConferido conferido = ParecerConferido.Conferir(
            new(motivoId, "Os documentos atendem ao edital.", [new(itens.ADecidir[0].ItemId, "ACEITO", null, null, null, null, null)], []),
            itens, [], [new MotivoDoParecer(motivoId, Domain.Enums.SentidoDoMotivo.Favoravel)], []).Value!;
        ParecerCifrado cifrado = new(Guid.CreateVersion7(), ConteudoCifradoDoParecer.Reidratar([1]),
            [new(Guid.CreateVersion7(), itens.ADecidir[0].ItemId, Guid.CreateVersion7(), ConteudoCifradoDoParecer.Reidratar([2]))],
            ConteudoCifradoDasMarcacoes.Reidratar([3]));
        _ = avaliacao.Concluir(designacao, conferido, cifrado, [cifrado.Itens[0].ComprovanteId], ultimoParecer: null, instante).Value
            ?? throw new InvalidOperationException("O parecer de teste não foi aceito.");
    }
}
