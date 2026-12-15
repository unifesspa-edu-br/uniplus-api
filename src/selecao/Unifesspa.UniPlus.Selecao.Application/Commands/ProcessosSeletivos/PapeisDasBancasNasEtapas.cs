namespace Unifesspa.UniPlus.Selecao.Application.Commands.ProcessosSeletivos;

using Domain.Entities;
using Domain.Enums;
using Domain.ProcessosSeletivos.Bancas;
using Domain.ProcessosSeletivos.Etapas;
using Domain.ValueObjects;

using Kernel.Results;

using Unifesspa.UniPlus.Configuracao.Contracts;

internal sealed class PapeisDasBancasNasEtapas(CadastrosDasEtapas cadastros, ProcessoSeletivo processo)
{
    internal async Task<IReadOnlyList<FieldError>> ConferirAsync(IReadOnlyList<EtapaProcessoInput> etapas, CancellationToken cancellationToken)
    {
        Dictionary<Guid, EtapaProcesso> existentes = processo.Etapas.ToDictionary(static etapa => etapa.Id);
        List<FieldError> erros = [];
        for (int indice = 0; indice < etapas.Count; indice++)
        {
            EtapaConferida etapa = EtapaConferida.De(etapas[indice], existentes);
            if (await AceitaConferenciaAsync(etapa, cancellationToken).ConfigureAwait(false))
                erros.AddRange(await BancasAsync(etapa, indice, cancellationToken).ConfigureAwait(false));
        }

        return erros;
    }

    private async Task<bool> AceitaConferenciaAsync(EtapaConferida etapa, CancellationToken cancellationToken)
    {
        if (etapa.Carater != CaraterEtapa.Conferencia) return false;
        Result<List<EtapaConferida>> resultado = await new ConferenciaDoTipoEDoCaraterDasEtapas(cadastros.TiposDeEtapa)
            .ConferirAsync([etapa], cancellationToken).ConfigureAwait(false);
        return resultado.IsSuccess;
    }

    private async Task<IReadOnlyList<FieldError>> BancasAsync(EtapaConferida etapa, int indice, CancellationToken cancellationToken)
    {
        List<FieldError> erros = [];
        for (int posicao = 0; posicao < etapa.Declarada.Bancas.Count; posicao++)
        {
            BancaDaEtapaInput banca = etapa.Declarada.Bancas[posicao];
            TipoDeBancaCopiado? tipo = await TipoAsync(etapa, banca, cancellationToken).ConfigureAwait(false);
            FieldError? erro = ConferenciaDaDeclaracaoDaEtapa.PapelDaBancaNaEtapa(etapa.Carater, tipo, $"etapas[{indice}].bancas[{posicao}].tipoBancaId");
            if (erro is not null) erros.Add(erro);
        }

        return erros;
    }

    private async Task<TipoDeBancaCopiado?> TipoAsync(EtapaConferida etapa, BancaDaEtapaInput banca, CancellationToken cancellationToken)
    {
        TipoDeBancaCopiado? mantida = CopiaMantidaDaBanca.De(etapa.Existente?.Bancas ?? [], banca.Id, banca.TipoBancaId);
        if (mantida is not null) return mantida;
        TipoBancaView? tipo = await cadastros.TiposDeBanca.ObterAsync(banca.TipoBancaId, cancellationToken).ConfigureAwait(false);
        return tipo is null ? null : CopiaDoTipoDeBanca.De(tipo);
    }
}
