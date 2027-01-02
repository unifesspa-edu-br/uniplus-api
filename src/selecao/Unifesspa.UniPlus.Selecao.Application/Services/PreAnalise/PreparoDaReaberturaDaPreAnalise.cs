namespace Unifesspa.UniPlus.Selecao.Application.Services.PreAnalise;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Services.AnaliseDosCadastros;
using Unifesspa.UniPlus.Selecao.Application.Services.CadastroDasBancas;
using Unifesspa.UniPlus.Selecao.Application.Services.Convocacoes;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas.PreAnalise;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>Prepara a reabertura pelo próprio avaliador e lê o que as travas precisam conferir.</summary>
public sealed class PreparoDaReaberturaDaPreAnalise(IAvaliacoesDaConvocacaoRepository avaliacoes,
    RascunhoDaPreAnaliseConcluida rascunhos, FormulariosDaBancaNaConvocacao formularios,
    IComprovanteDaInscricaoRepository comprovantes, ICadastroDaBancaRepository cadastros)
{
    /// <returns>Nulo quando não há o que reabrir: o cadastro não foi lido, ou não tem conclusão.</returns>
    internal async Task<ReaberturaPreparada?> PrepararAsync(CadastroLidoAntesDasTravas lido, CancellationToken cancellationToken)
    {
        if (lido.Documentos?.Conteudo.PreAnalise is null
            || await avaliacoes.ObterUltimaConclusaoAsync(lido.Avaliacao.Id, cancellationToken).ConfigureAwait(false) is not { } ultima)
        {
            return null;
        }

        return await rascunhos.PrepararAsync(ultima, cancellationToken).ConfigureAwait(false);
    }

    /// <summary>A recusa quando a banca está encerrada; chamado já com as travas tomadas, para valer o encerramento feito durante a espera.</summary>
    internal Task<DomainError?> RecusaDaEncerradaAsync(CadastroLidoAntesDasTravas lido, CancellationToken cancellationToken) =>
        RecusaDaBancaEncerrada.LerAsync(cadastros, lido.Encaminhamento.ProcessoSeletivoId, lido.Encaminhamento.BancaId, cancellationToken);

    /// <summary>
    /// O prazo e os envios dos formulários que a banca confere; chamado já com as travas tomadas, para valer a prorrogação ou o envio
    /// confirmado durante a espera.
    /// </summary>
    /// <returns>Nulo quando não há o que reabrir.</returns>
    internal async Task<IReadOnlyCollection<FormularioConferido>?> LerParaReverAsync(CadastroLidoAntesDasTravas lido,
        ReaberturaPreparada? preparada, DateTimeOffset instante, CancellationToken cancellationToken)
    {
        if (preparada is null)
        {
            return null;
        }

        EncaminhamentoDaConvocacao encaminhamento = lido.Encaminhamento;
        IReadOnlyList<FormularioDaChamada> daBanca = await formularios.ListarAsync(encaminhamento.ProcessoSeletivoId,
            lido.Documentos!.Conteudo.PreAnalise!.Banca, encaminhamento.InscricaoId, encaminhamento.ConvocacaoId, cancellationToken)
            .ConfigureAwait(false);
        IReadOnlyList<ComprovanteInscricao> emitidos = await comprovantes
            .ListarDaInscricaoAsync(encaminhamento.InscricaoId, cancellationToken).ConfigureAwait(false);
        return FormulariosParaRever.De(daBanca, emitidos, (encaminhamento.ConvocacaoId, preparada.Ultima.ConcluidaEm), instante);
    }
}
