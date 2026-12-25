namespace Unifesspa.UniPlus.Selecao.Domain.AgendaDasBancas;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>
/// A ordem das conferências de informar os links. Os dois campos são conferidos e somam as recusas. Com um campo recusado, as salas não
/// são comparadas, porque a comparação precisa dele.
/// </summary>
internal static class ConferenciaDosLinks
{
    /// <param name="naoPodemSerInformados">Os links que a sessão não admite informar.</param>
    /// <param name="pedidos">Os links do pedido.</param>
    /// <param name="gravados">Os links que a sessão já tem.</param>
    /// <returns>Os links que mudam, com nulo no que fica como está.</returns>
    internal static Result<LinksAbertos> Conferir(RecusasDosLinks naoPodemSerInformados, LinksPedidos pedidos, LinksAbertos gravados)
    {
        (LinkDaSala? Link, FieldError? Recusa) entrevista = Ler("linkDaEntrevista", pedidos.Entrevista, naoPodemSerInformados.Entrevista);
        (LinkDaSala? Link, FieldError? Recusa) discussao = Ler("linkDaDiscussao", pedidos.Discussao, naoPodemSerInformados.Discussao);
        FieldError[] dosCampos = [.. new[] { entrevista.Recusa, discussao.Recusa }.OfType<FieldError>()];
        return dosCampos.Length > 0
            ? Result<LinksAbertos>.ValidationFailure(dosCampos)
            : DasSalas(new(entrevista.Link, discussao.Link), gravados);
    }

    private static (LinkDaSala? Link, FieldError? Recusa) Ler(string campo, string? texto, DomainError? naoPodeSerInformado)
    {
        if (texto is null)
        {
            return (null, null);
        }

        LinkDaSala? link = naoPodeSerInformado is null ? LinkDaSala.Ler(texto) : null;
        return link is null ? (null, new(campo, naoPodeSerInformado ?? SessaoDaBancaErrors.LinkInvalido())) : (link, null);
    }

    private static Result<LinksAbertos> DasSalas(LinksAbertos informados, LinksAbertos gravados)
    {
        if (NaMesmaSala(informados.Entrevista ?? gravados.Entrevista, informados.Discussao ?? gravados.Discussao))
        {
            return Result<LinksAbertos>.Failure(SessaoDaBancaErrors.LinksDaMesmaSala());
        }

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
