namespace Unifesspa.UniPlus.Ingresso.Application.Commands.Chamadas;

using Unifesspa.UniPlus.Ingresso.Domain.Entities;
using Unifesspa.UniPlus.Ingresso.Domain.Errors;
using Unifesspa.UniPlus.Ingresso.Domain.ValueObjects;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Contracts;

/// <summary>
/// Soma as recusas da chamada, na ordem da fase, da chamada, dos formulários e da lista, e só então convoca. Não lê
/// nem grava. As mensagens apontam a posição na lista e nunca repetem o número da inscrição.
/// </summary>
internal static class ConferenciaDaChamada
{
    public static Result<Chamada> Conferir(
        PublicarChamadaCommand command,
        FaseNaVersaoVigente fase,
        Result<Chamada> proposta,
        IReadOnlyList<FormularioSemPrazoDeEnvio> semPrazo,
        IReadOnlyDictionary<string, InscricaoAConvocar> inscricoes)
    {
        ItemDaLista[] itens = [.. command.Convocados.Select((convocado, indice) =>
            ItemDaLista.Conferir(convocado, indice, fase, inscricoes))];
        List<FieldError> recusas =
        [
            .. RecusasDaFase(fase),
            .. proposta.Errors,
            .. semPrazo.Select(RecusaDoFormulario),
            .. RecusasDaLista(command.Convocados, itens),
        ];

        return recusas.Count > 0
            ? Result<Chamada>.ValidationFailure(recusas)
            : Result<Chamada>.Success(Convocar(proposta.Value!, itens));
    }

    private static IEnumerable<FieldError> RecusasDaLista(IReadOnlyList<ConvocadoInformado> convocados, ItemDaLista[] itens) =>
    [
        .. itens.Select(static item => item.SemInscricao).OfType<FieldError>(),
        .. ListaDeConvocados.Criar(convocados).Errors,
        .. itens.Select(static item => item.ForaDaInscricao).OfType<FieldError>(),
        .. itens.Select(static item => item.CursoForaDoEdital).OfType<FieldError>(),
        .. itens.Select(static item => item.ModalidadeForaDaOferta).OfType<FieldError>(),
    ];

    private static Chamada Convocar(Chamada chamada, IEnumerable<ItemDaLista> itens)
    {
        foreach (ItemDaLista item in itens)
        {
            chamada.Convocar(item.Inscricao!.Id, item.Posicao, item.Grupo!);
        }

        return chamada;
    }

    private static IEnumerable<FieldError> RecusasDaFase(FaseNaVersaoVigente fase) => fase.OrganizadaEmChamadas
        ? []
        : [new FieldError(null, new DomainError(
            ChamadaErrorCodes.FaseSemChamadas, "Escolha uma fase do edital organizada em chamadas."))];

    private static FieldError RecusaDoFormulario(FormularioSemPrazoDeEnvio formulario) =>
        formulario.LimiteQueImpede == LimiteDoEnvio.Fim
            ? new FieldError("inicioDoEnvio", new DomainError(ChamadaErrorCodes.FormularioSemPrazo,
                $"O fim do envio que o edital fixa para o formulário «{formulario.Titulo}» já passou ou é anterior ao início "
                + "da chamada. Retifique o edital para retirar ou adiar essa data. Se ela ainda não passou, também é possível "
                + "antecipar o início da chamada."))
            : new FieldError("fimDoEnvio", new DomainError(ChamadaErrorCodes.FormularioSemPrazo,
                $"O edital só abre o envio do formulário «{formulario.Titulo}» depois do fim desta chamada. Adie o fim da "
                + "chamada ou retifique o edital."));
}
