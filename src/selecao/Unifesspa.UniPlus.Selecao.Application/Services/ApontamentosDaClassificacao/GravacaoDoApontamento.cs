namespace Unifesspa.UniPlus.Selecao.Application.Services.ApontamentosDaClassificacao;

using Unifesspa.UniPlus.Application.Abstractions.Authentication;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.Commands.ApontamentosDaClassificacao;
using Unifesspa.UniPlus.Selecao.Application.DTOs.ApontamentosDaClassificacao;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>Adiciona à transação atual o apontamento de um pedido já conferido, com o texto cifrado.</summary>
internal sealed class GravacaoDoApontamento(ICifradorDeTextoSensivel cifrador, IApontamentosDeErroRepository apontamentos, IUserContext usuario)
{
    internal async Task<ReciboDoApontamentoDto> GravarAsync(
        ApontarErroNaClassificacaoCommand command, CalculoDaClassificacao calculo, DateTimeOffset instante, CancellationToken ct)
    {
        TextoSensivelCifrado texto = await cifrador.CifrarAsync(TextoSensivel.Criar(command.Pedido.TextoDoErro), ct).ConfigureAwait(false);
        ErroApontadoNoCalculo apontamento = ErroApontadoNoCalculo.Registrar(calculo, command.AtoAutorizado.Vinculos.BancaId,
            command.Pedido.Pessoa, texto, new(usuario.UserId!, usuario.NomeCompleto, instante));
        apontamentos.Adicionar(apontamento);
        return new(apontamento.Id, instante);
    }
}
