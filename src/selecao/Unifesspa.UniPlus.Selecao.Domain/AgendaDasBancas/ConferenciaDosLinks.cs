namespace Unifesspa.UniPlus.Selecao.Domain.AgendaDasBancas;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>
/// Confere a situação e o formato dos links e compara as salas quando os dois links estão disponíveis.
/// </summary>
internal static class ConferenciaDosLinks
{
    /// <param name="naoPodemSerInformados">Os links que a sessão não admite informar.</param>
    /// <param name="pedidos">Os links do pedido.</param>
    /// <param name="gravados">Os links que a sessão já tem.</param>
    /// <returns>Os links que mudam, com nulo no que fica como está.</returns>
    internal static Result<LinksAbertos> Conferir(RecusasDosLinks naoPodemSerInformados, LinksPedidos pedidos, LinksAbertos gravados)
    {
        LinkDaSala? entrevista = LinkDaSala.Ler(pedidos.Entrevista);
        LinkDaSala? discussao = LinkDaSala.Ler(pedidos.Discussao);
        List<FieldError> recusas = [];
        AcrescentarSituacao(recusas, "linkDaEntrevista", pedidos.Entrevista, naoPodemSerInformados.Entrevista);
        AcrescentarSituacao(recusas, "linkDaDiscussao", pedidos.Discussao, naoPodemSerInformados.Discussao);
        AcrescentarFormato(recusas, "linkDaEntrevista", pedidos.Entrevista, entrevista);
        AcrescentarFormato(recusas, "linkDaDiscussao", pedidos.Discussao, discussao);
        LinkDaSala? compararEntrevista = pedidos.Entrevista is null ? gravados.Entrevista : entrevista;
        LinkDaSala? compararDiscussao = pedidos.Discussao is null ? gravados.Discussao : discussao;
        if (NaMesmaSala(compararEntrevista, compararDiscussao)) recusas.Add(new(null, SessaoDaBancaErrors.LinksDaMesmaSala()));
        return recusas.Count > 0 ? Result<LinksAbertos>.ValidationFailure(recusas) : DasSalas(new(entrevista, discussao), gravados);
    }

    private static void AcrescentarSituacao(List<FieldError> recusas, string campo, string? texto, DomainError? recusa)
    {
        if (texto is not null && recusa is not null) recusas.Add(new(campo, recusa));
    }

    private static void AcrescentarFormato(List<FieldError> recusas, string campo, string? texto, LinkDaSala? link)
    {
        if (texto is not null && link is null) recusas.Add(new(campo, SessaoDaBancaErrors.LinkInvalido()));
    }

    private static Result<LinksAbertos> DasSalas(LinksAbertos informados, LinksAbertos gravados)
    {
        LinksAbertos mudam = new(SeMuda(informados.Entrevista, gravados.Entrevista), SeMuda(informados.Discussao, gravados.Discussao));
        return mudam is { Entrevista: null, Discussao: null }
            ? Result<LinksAbertos>.Failure(SessaoDaBancaErrors.SemAlteracao())
            : Result<LinksAbertos>.Success(mudam);
    }

    private static bool NaMesmaSala(LinkDaSala? entrevista, LinkDaSala? discussao) =>
        entrevista is not null && discussao is not null && entrevista.LevaAMesmaSalaQue(discussao);

    private static LinkDaSala? SeMuda(LinkDaSala? informado, LinkDaSala? gravado) =>
        informado is null || informado.IgualA(gravado) ? null : informado;
}
