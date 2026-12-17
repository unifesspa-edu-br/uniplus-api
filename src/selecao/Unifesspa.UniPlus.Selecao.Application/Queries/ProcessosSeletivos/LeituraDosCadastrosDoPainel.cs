namespace Unifesspa.UniPlus.Selecao.Application.Queries.ProcessosSeletivos;

using Abstractions;

using Commands.ProcessosSeletivos;

using Domain.Entities;
using Domain.Interfaces;
using Domain.MotivosDeDecisao;
using Domain.ProcessosSeletivos.Assinantes;
using Domain.ProcessosSeletivos.ConceitoDaAvaliacao;
using Domain.ProcessosSeletivos.ProvaPresencial;
using Domain.ValueObjects;

using Kernel.Results;

using Services;

/// <summary>
/// O que o painel de conformidade lê dos cadastros vivos além do catálogo, uma vez e como valor: o calendário vigente, as regras
/// citadas e os corretores delas, os tipos de ato únicos com os atos criadores do processo a precedência entre fases e as listas de assinantes alteradas desde a versão publicada. É a mesma leitura
/// que a publicação e a retificação fazem, sem bloqueio nem versão, no instante da consulta: o painel é previsão e a operação
/// confere de novo.
/// </summary>
public sealed class LeituraDosCadastrosDoPainel(
    LeituraDoContextoDeContagemDePrazos contextos,
    LeituraDasRegrasCitadasNaConfiguracao leituraDasRegras,
    LeituraDosTiposDeAtoUnicosDoPainel tiposDeAto,
    LeituraDasPrecedenciasDosCadastros precedencias,
    ConferenciaDosMunicipiosNoGeo municipios,
    LeituraDosAssinantesDaConfiguracao assinantes)
{
    internal async Task<LeiturasDoPainel> LerAsync(
        ProcessoSeletivo processo, VersaoPublicadaNoPainel publicada, MotivosEscolhidos escolhidos, CancellationToken cancellationToken)
    {
        ContextoDeContagemDePrazos contexto = await contextos.LerAsync(cancellationToken).ConfigureAwait(false);
        RegrasCitadasNaConfiguracao regras = await leituraDasRegras.LerAsync(processo, cancellationToken).ConfigureAwait(false);
        TiposDeAtoUnicosPorObjeto tipos = await tiposDeAto.LerAsync(processo, contexto.FusoInstitucional, publicada.TiposCongelados, cancellationToken).ConfigureAwait(false);
        PrecedenciasDosCadastros lidas = await precedencias
            .LerAsync(publicada.Fases, processo.CronogramaFases, cancellationToken)
            .ConfigureAwait(false);

        Result<MunicipiosConferidosNoGeo> conferidos = await municipios.ConferirAsync(processo.ProvaPresencial, cancellationToken).ConfigureAwait(false);
        CadastroDosAssinantes cadastro = await assinantes.LerAsync(publicada.Fases, processo.CronogramaFases, cancellationToken).ConfigureAwait(false);
        return new LeiturasDoPainel(contexto, regras, tipos, escolhidos, lidas, conferidos.Value ?? MunicipiosConferidosNoGeo.Nenhum, cadastro);
    }


}

/// <summary>Os cadastros que o painel lê além do catálogo e da versão vigente.</summary>
internal sealed record LeiturasDoPainel(
    ContextoDeContagemDePrazos Contexto,
    RegrasCitadasNaConfiguracao Regras,
    TiposDeAtoUnicosPorObjeto TiposDeAtoUnicos,
    MotivosEscolhidos MotivosEscolhidos,
    PrecedenciasDosCadastros Precedencias,
    MunicipiosConferidosNoGeo MunicipiosDoGeo,
    CadastroDosAssinantes Assinantes);
