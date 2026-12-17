namespace Unifesspa.UniPlus.Selecao.Application.Queries.ComposicaoDasBancas;

using Unifesspa.UniPlus.Application.Abstractions.Messaging;
using Unifesspa.UniPlus.Kernel.Results;

/// <summary>
/// Procura a conta de uma pessoa pelo CPF completo, para quem designa na banca. A consulta leva o leitor do corpo da
/// requisição, não o corpo: o corpo só é lido depois que a permissão na banca é confirmada. O leitor, como o CPF que ele
/// entrega, fica fora do texto da consulta, porque o texto pode ir parar em registro de execução.
/// </summary>
public sealed record ConsultarContaParaDesignacaoQuery(Guid ProcessoId, Guid FaseId, Guid? EtapaId, Guid BancaId, LeitorDoCorpoDaConsulta LeitorDoCorpo)
    : IQuery<Result<ContaParaDesignacaoDto>>
{
    public override string ToString() =>
        $"{nameof(ConsultarContaParaDesignacaoQuery)} {{ ProcessoId = {ProcessoId}, FaseId = {FaseId}, EtapaId = {EtapaId}, BancaId = {BancaId} }}";
}

/// <summary>O CPF completo da pessoa cuja conta se procura; só esta operação o recebe no corpo.</summary>
/// <param name="Cpf">O CPF, com ou sem pontuação.</param>
public sealed record PedidoDeConsultaDeConta(string? Cpf)
{
    /// <summary>Não imprime o CPF: o texto do objeto pode ir parar em registro de execução.</summary>
    public override string ToString() => nameof(PedidoDeConsultaDeConta);
}

/// <summary>
/// A conta encontrada: o identificador, o nome para exibição e o CPF que a pessoa que consulta informou, nunca lido de
/// cadastro. A permissão de designar na unidade da fase autoriza exatamente estes três campos.
/// </summary>
/// <param name="ContaId">O identificador da conta, igual ao <c>sub</c> que o Uni+ aceita.</param>
/// <param name="NomeParaExibicao">O nome com que a pessoa é mostrada a quem designa.</param>
/// <param name="Cpf">Os onze dígitos do CPF informado no pedido.</param>
public sealed record ContaParaDesignacaoDto(string ContaId, string NomeParaExibicao, string Cpf)
{
    /// <summary>Não imprime nenhum dos campos: o texto do objeto pode ir parar em registro de execução.</summary>
    public override string ToString() => nameof(ContaParaDesignacaoDto);
}
