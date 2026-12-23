namespace Unifesspa.UniPlus.Selecao.Application.Services.ApontamentosDaClassificacao;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.Commands.ApontamentosDaClassificacao;
using Unifesspa.UniPlus.Selecao.Application.Services.ClassificacaoPelaBanca;
using Unifesspa.UniPlus.Selecao.Application.Services.DecisaoDaHomologacao;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <param name="Calculo">Nulo quando o cálculo não pode receber apontamento; então há recusa.</param>
internal sealed record ApontamentoConferido(CalculoDaClassificacao? Calculo, IReadOnlyList<FieldError> Recusas);

/// <summary>Confere, na versão do edital que autorizou o ato, o cálculo e o alvo do apontamento, e se o mesmo erro já foi apontado.</summary>
internal sealed class ConferenciaDoApontamento(DisponibilidadeDasInscricoes disponibilidade, ConferenciaDoCalculoDaBanca conferenciaDoCalculo,
    IApontamentosDeErroRepository apontamentos, ComparacaoDoParecer comparacaoDoTexto, LeituraDoResultadoPublicado resultadoPublicado)
{
    private static readonly FieldError PessoaIndisponivel = new("inscricaoId", new DomainError(
        ParecerDaInscricaoErrorCodes.InscricaoNaoDisponivel, "A inscrição não está disponível neste curso para o apontamento."));

    private static readonly FieldError Repetido = new("textoDoErro", new DomainError(
        ApontamentoDaClassificacaoErrorCodes.Repetido, "Este erro já foi apontado neste cálculo, com o mesmo texto."));

    private static readonly FieldError JaPublicado = new(null, new DomainError(
        ApontamentoDaClassificacaoErrorCodes.ResultadoJaPublicado, "O resultado deste cálculo já foi publicado e não aceita apontamento."));

    internal async Task<ApontamentoConferido> ConferirAsync(
        ApontarErroNaClassificacaoCommand command, ConfiguracaoVigente versao, CancellationToken ct)
    {
        IReadOnlyList<Guid> apontadas = command.Pedido.Pessoa is { } pessoa ? [pessoa.InscricaoId] : [];
        IReadOnlyCollection<Guid> alcancadas = await disponibilidade.AlcancadasPelaBancaAsync(
            command.ProcessoSeletivoId, versao, command.AtoAutorizado, apontadas, ct).ConfigureAwait(false);
        CalculoConferido conferido = await conferenciaDoCalculo.ConferirAsync(command.CalculoId, command.AtoAutorizado,
            command.ProcessoSeletivoId, versao, alcancadas, ct).ConfigureAwait(false);
        if (conferido.Calculo is null || conferido.Recusas.Count > 0)
            return new(null, conferido.Recusas);
        if (await RecusaDaPublicacaoAsync(conferido.Calculo, versao, ct).ConfigureAwait(false) is { } publicado)
            return new(null, [publicado]);
        return new(conferido.Calculo, await RecusasDoAlvoAsync(command.Pedido, conferido.Calculo, alcancadas, ct).ConfigureAwait(false));
    }

    // Publicado o resultado do item, com cálculo ligado ao ato ou não, não se aponta erro nele. A falha da leitura é recusa.
    private async Task<FieldError?> RecusaDaPublicacaoAsync(CalculoDaClassificacao calculo, ConfiguracaoVigente versao, CancellationToken ct)
    {
        Result<ResultadoPublicadoDoItem> lido = await resultadoPublicado.LerAsync(calculo.ProcessoSeletivoId,
            IdentidadeDoItemDoEdital.DaChaveGravada(calculo.ItemDoEdital), versao.NumeroDaVersao, ct).ConfigureAwait(false);
        if (lido.IsFailure)
            return new(null, lido.Error!);
        return lido.Value is ResultadoPublicadoDoItem.NaoPublicado ? null : JaPublicado;
    }

    private async Task<IReadOnlyList<FieldError>> RecusasDoAlvoAsync(
        PedidoDeApontamento pedido, CalculoDaClassificacao calculo, IReadOnlyCollection<Guid> alcancadas, CancellationToken ct)
    {
        if (pedido.AlvoIncompleto)
            return [];
        // Procurar a repetição de quem a banca não alcança diria que há um apontamento sobre essa pessoa.
        if (pedido.Pessoa is { } pessoa && !(alcancadas.Contains(pessoa.InscricaoId) && calculo.Participa(pessoa)))
            return [PessoaIndisponivel];
        return pedido.TextoValido && await JaFoiApontadoAsync(pedido, calculo.Id, ct).ConfigureAwait(false) ? [Repetido] : [];
    }

    private async Task<bool> JaFoiApontadoAsync(PedidoDeApontamento pedido, Guid calculoId, CancellationToken ct)
    {
        TextoSensivel texto = TextoSensivel.Criar(pedido.TextoDoErro);
        foreach (ErroApontadoNoCalculo anterior in await apontamentos.ListarSemEncerramentoAsync(calculoId, pedido.Pessoa, ct).ConfigureAwait(false))
        {
            if (await comparacaoDoTexto.MesmoTextoAsync(texto, anterior.TextoDoErro, ct).ConfigureAwait(false))
                return true;
        }

        return false;
    }
}
