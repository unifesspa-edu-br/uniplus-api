namespace Unifesspa.UniPlus.Selecao.Application.Services.PareceresDaClassificacao;

using Unifesspa.UniPlus.Application.Abstractions.Authentication;
using Unifesspa.UniPlus.Selecao.Application.Commands.PareceresDaClassificacao;
using Unifesspa.UniPlus.Selecao.Application.DTOs.PareceresDaClassificacao;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>Adiciona à transação atual um parecer por inscrição de um pedido já conferido.</summary>
internal sealed class GravacaoDosPareceres(ICifradorDeTextoSensivel cifrador, IPareceresDaClassificacaoRepository pareceres, IUserContext usuario)
{
    internal async Task<ReciboDosPareceresDto> GravarAsync(
        EmitirPareceresDaClassificacaoCommand command, ParecerDaClassificacaoConferido conferido, DateTimeOffset instante, CancellationToken ct)
    {
        CalculoDaClassificacao calculo = conferido.Calculo ?? throw new ArgumentException("Só se grava o parecer sobre um cálculo conferido.", nameof(conferido));
        ConteudoDoParecerDaClassificacao conteudo = await ConteudoAsync(command.Pedido, ct).ConfigureAwait(false);
        AutoriaDoRegistro autoria = new(usuario.UserId!, usuario.NomeCompleto, instante);
        IReadOnlyList<SituacaoDaPessoaNoCalculo> pessoas = SituacaoDaPessoaNoCalculo.DasPessoas(calculo, command.Pedido.Inscricoes.Ids);
        foreach (SituacaoDaPessoaNoCalculo pessoa in pessoas)
            pareceres.Adicionar(ParecerDaClassificacao.Registrar(calculo, pessoa, command.AtoAutorizado.Vinculos.BancaId, conteudo, autoria,
                conferido.Anteriores.GetValueOrDefault(pessoa.InscricaoId)?.Parecer.Id));
        return new(pessoas.Count, instante);
    }

    private async Task<ConteudoDoParecerDaClassificacao> ConteudoAsync(PedidoDoParecer pedido, CancellationToken ct)
    {
        TextoSensivelCifrado? texto = pedido.TextoComplementar is null
            ? null
            : await cifrador.CifrarAsync(TextoSensivel.Criar(pedido.TextoComplementar), ct).ConfigureAwait(false);
        return new(pedido.MotivoId, ItensDoEditalDescumpridos.Criar(pedido.ItensDescumpridos).Value!, texto);
    }
}
