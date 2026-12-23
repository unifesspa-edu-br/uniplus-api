namespace Unifesspa.UniPlus.Selecao.Application.Services.CadastrosDaBanca;

using Domain.Entities;
using Domain.Enums;
using Domain.Interfaces;
using Domain.ProcessosSeletivos.Bancas.AnaliseDosDocumentos;

using DTOs.CadastrosDaBanca;

using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Kernel.Results;

/// <summary>O rascunho das marcações como quem está com o cadastro o vê.</summary>
internal sealed record MarcacoesSalvas(RascunhoDaConferenciaDto Rascunho, ConteudoDoRascunho Conteudo)
{
    internal IReadOnlyList<ItemAConferirDto> Responder(IReadOnlyList<ItemAConferirDto> itens, DateTimeOffset? enviadoEm) =>
        [.. itens.Select(item => Conteudo.Marcacoes.SingleOrDefault(marcacao => marcacao.Chave == item.Chave) is { } marcada
            ? item with
            {
                Resposta = marcada.Resposta.Codigo(),
                MarcadaEm = marcada.MarcadaEm,
                AnteriorAoReenvio = enviadoEm > marcada.MarcadaEm,
            }
            : item)];

    public override string ToString() => nameof(MarcacoesSalvas);
}

/// <summary>Lê o rascunho de quem está com o cadastro. Quem pode abrir o cadastro já foi conferido.</summary>
public sealed class LeituraDasMarcacoesSalvas(
    IRascunhosDaConferenciaRepository rascunhos, ICifradorDoParecer cifrador, ItensDeConferenciaDoCadastro itens)
{
    // Quem só conduz a banca vê as marcações registradas, e não o que a pessoa ainda está marcando.
    internal async Task<Result<MarcacoesSalvas?>> LerAsync(CadastroAbertoParaLer aberto, CancellationToken cancellationToken)
    {
        if (!aberto.Leitor.EstaCom(aberto.Avaliacao) || aberto.Avaliacao.AtribuicaoVigenteId is not { } atribuicao)
        {
            return Result<MarcacoesSalvas?>.Success(null);
        }

        RascunhoLido? salvo = await rascunhos.LerAsync(atribuicao, cancellationToken).ConfigureAwait(false);
        if (salvo is null)
        {
            return Result<MarcacoesSalvas?>.Success(null);
        }

        return await NaListaAtualAsync(salvo, aberto, cancellationToken).ConfigureAwait(false);
    }

    private async Task<Result<MarcacoesSalvas?>> NaListaAtualAsync(
        RascunhoLido salvo, CadastroAbertoParaLer aberto, CancellationToken cancellationToken)
    {
        ConteudoDoRascunho conteudo = await cifrador
            .DecifrarRascunhoAsync(salvo.Rascunho.Id, salvo.Rascunho.Conteudo, cancellationToken).ConfigureAwait(false);
        Result<IReadOnlyList<string>> continuam = await itens
            .ChavesQueContinuamAsync(conteudo.EscolhaDaListaId, aberto, cancellationToken).ConfigureAwait(false);
        return continuam.IsFailure
            ? Result<MarcacoesSalvas?>.Failure(continuam.Error!)
            : Result<MarcacoesSalvas?>.Success(new(new(salvo.Versao, salvo.Rascunho.GravadoEm),
                conteudo.NaLista(aberto.Conteudo.EscolhaDaListaId, continuam.Value!)));
    }
}
