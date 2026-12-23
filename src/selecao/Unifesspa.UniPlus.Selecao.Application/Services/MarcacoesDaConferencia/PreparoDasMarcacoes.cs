namespace Unifesspa.UniPlus.Selecao.Application.Services.MarcacoesDaConferencia;

using AnaliseDosCadastros;

using CadastrosDaBanca;

using Domain.Entities;
using Domain.Interfaces;
using Domain.ProcessosSeletivos.Bancas.AnaliseDosDocumentos;
using Domain.ProcessosSeletivos.Bancas.PreAnalise;
using Domain.ValueObjects;

using Kernel.Results;

using Unifesspa.UniPlus.Selecao.Application.Services.PreAnalise;

/// <summary>O rascunho como estava antes das travas e como ficaria com o pedido.</summary>
/// <param name="VersaoLida">A versão do rascunho sobre o qual o pedido foi aplicado; nula quando não havia.</param>
/// <param name="GravadoEm">Quando esse rascunho foi gravado.</param>
/// <param name="Mudanca">A aplicação do pedido, com as recusas dele.</param>
/// <param name="Cifrado">O conteúdo a gravar; nulo quando o pedido é recusado ou não muda nada.</param>
/// <param name="Chaves">Os itens de conferência que valem para o cadastro.</param>
internal sealed record MarcacoesPreparadas(string? VersaoLida, DateTimeOffset? GravadoEm, Result<MudancaNoRascunho> Mudanca,
    ConteudoCifradoDaConferencia? Cifrado, IReadOnlyList<string> Chaves)
{
    internal IReadOnlyList<string> SemMarcacao() =>
        [.. Chaves.Where(chave => !Mudanca.Value!.Conteudo.Marcacoes.Any(marcacao => marcacao.Chave == chave))];

    public override string ToString() => nameof(MarcacoesPreparadas);
}

/// <summary>
/// Aplica o pedido de gravação parcial sobre o que está salvo e cifra o resultado, antes de qualquer trava, porque cifrar e decifrar são
/// chamadas ao serviço de chaves.
/// </summary>
public sealed class PreparoDasMarcacoes(IRascunhosDaConferenciaRepository rascunhos, IAvaliacoesDaConvocacaoRepository avaliacoes,
    ICifradorDoParecer cifrador, ItensDeConferenciaDoCadastro itens, ContextoDosPedidosDoCadastro contextoDosPedidos)
{
    internal async Task<MarcacoesPreparadas> PrepararAsync(CadastroLidoAntesDasTravas lido, IReadOnlyList<MarcacaoInformada> marcacoes,
        AlteracoesDaPreAnalise daPreAnalise, DateTimeOffset instante, CancellationToken cancellationToken)
    {
        DocumentosDoParecer documentos = lido.Documentos!;
        RascunhoLido? salvo = await rascunhos.LerAsync(lido.Avaliacao.AtribuicaoVigenteId!.Value, cancellationToken).ConfigureAwait(false);
        Result<ConteudoDoRascunho> atual = await NaListaAtualAsync(salvo, documentos.Aberto, cancellationToken).ConfigureAwait(false);
        IReadOnlyList<string> chaves = documentos.Conteudo.ChavesDeConferencia();
        ContextoDosPedidos? contexto = await ContextoAsync(lido, daPreAnalise, instante, cancellationToken).ConfigureAwait(false);
        Result<MudancaNoRascunho> mudanca = atual.IsFailure
            ? Result<MudancaNoRascunho>.Failure(atual.Error!)
            : GravacaoParcial.Aplicar(atual.Value!, daPreAnalise, contexto, marcacoes.Count, () => atual.Value!.Com(
                marcacoes, chaves, documentos.Conteudo.ChavesOcultas, instante, [.. documentos.ComprovantesDaRevisao.Order()]));
        ConteudoCifradoDaConferencia? cifrado = mudanca is { IsSuccess: true, Value.Mudou: true }
            ? await cifrador.CifrarAsync(mudanca.Value!.Conteudo, cancellationToken).ConfigureAwait(false)
            : null;
        return new(salvo?.Versao, salvo?.Rascunho.GravadoEm, mudanca, cifrado, chaves);
    }

    private async Task<Result<ConteudoDoRascunho>> NaListaAtualAsync(
        RascunhoLido? salvo, CadastroAbertoParaLer aberto, CancellationToken cancellationToken)
    {
        ConteudoDoRascunho conteudo = salvo is null
            ? await DoRegistroVigenteAsync(aberto, cancellationToken).ConfigureAwait(false)
            : await cifrador.DecifrarRascunhoAsync(salvo.Rascunho.Id, salvo.Rascunho.Conteudo, cancellationToken).ConfigureAwait(false);
        Result<IReadOnlyList<string>> continuam = await itens
            .ChavesQueContinuamAsync(conteudo.EscolhaDaListaId, aberto, cancellationToken).ConfigureAwait(false);
        return continuam.IsFailure
            ? Result<ConteudoDoRascunho>.Failure(continuam.Error!)
            : Result<ConteudoDoRascunho>.Success(conteudo.NaLista(aberto.Conteudo.EscolhaDaListaId, continuam.Value!));
    }

    private async Task<ContextoDosPedidos?> ContextoAsync(CadastroLidoAntesDasTravas lido, AlteracoesDaPreAnalise daPreAnalise,
        DateTimeOffset instante, CancellationToken cancellationToken) =>
        daPreAnalise.Vazia
            ? null
            : await contextoDosPedidos.MontarAsync(
                    lido.Documentos!.Conteudo, (lido.Avaliacao.Id, lido.Encaminhamento), instante, cancellationToken)
                .ConfigureAwait(false);

    // O item omitido fica como está: o primeiro rascunho sobre um parecer da mesma atribuição parte das marcações dele. Quem recebeu o
    // cadastro por redistribuição começa sem nada.
    private async Task<ConteudoDoRascunho> DoRegistroVigenteAsync(CadastroAbertoParaLer aberto, CancellationToken cancellationToken)
    {
        ConteudoDoRascunho vazio = new(Guid.CreateVersion7(), aberto.Conteudo.EscolhaDaListaId, []);
        ParecerDaBanca? parecer = await ParecerDaAtribuicaoAsync(aberto.Avaliacao, cancellationToken).ConfigureAwait(false);
        if (parecer is null)
        {
            return vazio;
        }

        ConteudoDasMarcacoes registrado = await cifrador
            .DecifrarMarcacoesAsync(parecer.Id, parecer.Marcacoes, cancellationToken).ConfigureAwait(false);
        return vazio with { EscolhaDaListaId = registrado.EscolhaDaListaId, Marcacoes = Confirmadas(parecer, registrado) };
    }

    private async Task<ParecerDaBanca?> ParecerDaAtribuicaoAsync(AvaliacaoDaConvocacao avaliacao, CancellationToken cancellationToken)
    {
        if (avaliacao.ParecerVigenteId is not { } vigente)
        {
            return null;
        }

        ParecerDaBanca? parecer = await avaliacoes.ObterUltimoParecerAsync(avaliacao.Id, cancellationToken).ConfigureAwait(false);
        return parecer?.Id == vigente && parecer.AtribuicaoId == avaliacao.AtribuicaoVigenteId ? parecer : null;
    }

    // Registrar o parecer confirma todas as respostas sobre os documentos daquele momento: são o instante e os envios de cada uma.
    private static MarcacaoDoRascunho[] Confirmadas(ParecerDaBanca parecer, ConteudoDasMarcacoes registrado)
    {
        Guid[] envios = [.. parecer.Itens.Select(static item => item.ComprovanteId).Distinct().Order()];
        return [.. registrado.Marcacoes.Select(marcacao =>
            new MarcacaoDoRascunho(marcacao.Chave, marcacao.Resposta, parecer.RegistradoEm, envios))];
    }
}
