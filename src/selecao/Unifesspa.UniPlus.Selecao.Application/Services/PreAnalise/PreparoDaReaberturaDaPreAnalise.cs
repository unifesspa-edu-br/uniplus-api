namespace Unifesspa.UniPlus.Selecao.Application.Services.PreAnalise;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Services.AnaliseDosCadastros;
using Unifesspa.UniPlus.Selecao.Application.Services.CadastroDasBancas;
using Unifesspa.UniPlus.Selecao.Application.Services.Convocacoes;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas.AnaliseDosDocumentos;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas.PreAnalise;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>O que se decifra e se cifra antes das travas para reabrir: a conclusão e o rascunho que nasce dela.</summary>
internal sealed record ReaberturaPreparada(ConclusaoDaPreAnalise Ultima, Guid RascunhoId, ConteudoCifradoDaConferencia Rascunho);

public sealed class PreparoDaReaberturaDaPreAnalise(IAvaliacoesDaConvocacaoRepository avaliacoes, ICifradorDoParecer cifrador,
    FormulariosDaBancaNaConvocacao formularios, IComprovanteDaInscricaoRepository comprovantes,
    ICadastroDaBancaRepository cadastros)
{
    /// <returns>Nulo quando não há o que reabrir: o cadastro não foi lido, ou não tem conclusão.</returns>
    internal async Task<ReaberturaPreparada?> PrepararAsync(CadastroLidoAntesDasTravas lido, CancellationToken cancellationToken)
    {
        if (lido.Documentos?.Conteudo.PreAnalise is null
            || await avaliacoes.ObterUltimaConclusaoAsync(lido.Avaliacao.Id, cancellationToken).ConfigureAwait(false) is not { } ultima)
        {
            return null;
        }

        ConteudoDoRascunho rascunho = await DaConclusaoAsync(ultima, cancellationToken).ConfigureAwait(false);
        return new(ultima, rascunho.RascunhoId, await cifrador.CifrarAsync(rascunho, cancellationToken).ConfigureAwait(false));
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

    // Os pedidos já entregues continuam entregues: o rascunho parte só das marcações e do parecer preliminar.
    private async Task<ConteudoDoRascunho> DaConclusaoAsync(ConclusaoDaPreAnalise ultima, CancellationToken cancellationToken)
    {
        ConteudoDasMarcacoes registrado = await cifrador
            .DecifrarMarcacoesAsync(ultima.Id, ultima.Marcacoes, cancellationToken).ConfigureAwait(false);
        return new(Guid.CreateVersion7(), registrado.EscolhaDaListaId, [.. registrado.Marcacoes.Select(marcacao =>
            new MarcacaoDoRascunho(marcacao.Chave, marcacao.Resposta, ultima.ConcluidaEm, ultima.ComprovantesConferidos))])
        {
            ParecerPreliminar = await ParecerAsync(ultima, cancellationToken).ConfigureAwait(false),
        };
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
