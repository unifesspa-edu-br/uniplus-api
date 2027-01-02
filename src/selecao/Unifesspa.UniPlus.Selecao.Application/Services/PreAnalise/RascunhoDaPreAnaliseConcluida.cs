namespace Unifesspa.UniPlus.Selecao.Application.Services.PreAnalise;

using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas.AnaliseDosDocumentos;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas.PreAnalise;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>O que se decifra e se cifra antes das travas para reabrir: a conclusão e o rascunho que nasce dela.</summary>
internal sealed record ReaberturaPreparada(ConclusaoDaPreAnalise Ultima, Guid RascunhoId, ConteudoCifradoDaConferencia Rascunho);

/// <summary>Monta, a partir de uma conclusão, o rascunho com que quem pré-analisou volta a trabalhar no cadastro.</summary>
public sealed class RascunhoDaPreAnaliseConcluida(ICifradorDoParecer cifrador)
{
    // Os pedidos já entregues continuam entregues: o rascunho parte só da lista, das marcações e do parecer preliminar.
    internal async Task<ReaberturaPreparada> PrepararAsync(ConclusaoDaPreAnalise ultima, CancellationToken cancellationToken)
    {
        ConteudoDasMarcacoes registrado = await cifrador
            .DecifrarMarcacoesAsync(ultima.Id, ultima.Marcacoes, cancellationToken).ConfigureAwait(false);
        ConteudoDoRascunho rascunho = new(Guid.CreateVersion7(), registrado.EscolhaDaListaId, [.. registrado.Marcacoes.Select(marcacao =>
            new MarcacaoDoRascunho(marcacao.Chave, marcacao.Resposta, ultima.ConcluidaEm, ultima.ComprovantesConferidos))])
        {
            ParecerPreliminar = await ParecerAsync(ultima, cancellationToken).ConfigureAwait(false),
        };
        return new(ultima, rascunho.RascunhoId, await cifrador.CifrarAsync(rascunho, cancellationToken).ConfigureAwait(false));
    }

    private async Task<ParecerPreliminarDoRascunho?> ParecerAsync(ConclusaoDaPreAnalise ultima, CancellationToken cancellationToken)
    {
        if (ultima.ParecerPreliminar is not { } cifrado)
        {
            return null;
        }

        ConteudoDoParecerPreliminar preliminar = await cifrador
            .DecifrarParecerPreliminarAsync(ultima.Id, cifrado, cancellationToken).ConfigureAwait(false);
        return new(preliminar.MotivoId, preliminar.Texto);
    }
}
