namespace Unifesspa.UniPlus.Ingresso.Application.Commands.Chamadas;

using Unifesspa.UniPlus.Ingresso.Domain.Errors;
using Unifesspa.UniPlus.Ingresso.Domain.ValueObjects;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Contracts;

/// <summary>
/// Uma pessoa da lista confrontada com a inscrição e a oferta. A conferência que depende da anterior só corre quando
/// a anterior passou, e cada item guarda no máximo uma destas três recusas.
/// </summary>
internal sealed record ItemDaLista(int Posicao)
{
    public InscricaoAConvocar? Inscricao { get; init; }

    public GrupoDeVagasDeOrigem? Grupo { get; init; }

    public FieldError? SemInscricao { get; init; }

    public FieldError? ForaDaInscricao { get; init; }

    public FieldError? ForaDaOferta { get; init; }

    public static ItemDaLista Conferir(
        ConvocadoInformado convocado, int indice, FaseNaVersaoVigente fase,
        IReadOnlyDictionary<string, InscricaoAConvocar> inscricoes) =>
        convocado.NumeroInscricao is not null && inscricoes.TryGetValue(convocado.NumeroInscricao, out InscricaoAConvocar? inscricao)
            ? ConferirCurso(convocado, indice, fase, inscricao)
            : new ItemDaLista(convocado.Posicao)
            {
                SemInscricao = Recusa(indice, "numeroInscricao", ConvocacaoErrorCodes.InscricaoNaoEncontrada,
                    "Não há inscrição enviada e ativa com este número no processo."),
            };

    private static ItemDaLista ConferirCurso(
        ConvocadoInformado convocado, int indice, FaseNaVersaoVigente fase, InscricaoAConvocar inscricao) =>
        inscricao.OfertasEscolhidas.Contains(convocado.OfertaCursoId)
            ? ConferirModalidade(convocado, indice, fase, inscricao)
            : new ItemDaLista(convocado.Posicao)
            {
                ForaDaInscricao = Recusa(indice, "ofertaCursoId", ConvocacaoErrorCodes.OfertaForaDaInscricao,
                    "A pessoa não escolheu este curso."),
            };

    private static ItemDaLista ConferirModalidade(
        ConvocadoInformado convocado, int indice, FaseNaVersaoVigente fase, InscricaoAConvocar inscricao) =>
        GrupoDeOrigem(convocado, fase) is { } grupo
            ? new ItemDaLista(convocado.Posicao) { Inscricao = inscricao, Grupo = grupo }
            : new ItemDaLista(convocado.Posicao)
            {
                ForaDaOferta = Recusa(indice, "modalidadeCodigo", ConvocacaoErrorCodes.ModalidadeForaDaOferta,
                    "O curso não oferta esta modalidade no edital vigente."),
            };

    // Vale a modalidade que a oferta declara, tenha ou não vaga.
    private static GrupoDeVagasDeOrigem? GrupoDeOrigem(ConvocadoInformado convocado, FaseNaVersaoVigente fase)
    {
        OfertaNaVersaoVigente? oferta = fase.Ofertas.FirstOrDefault(item => item.OfertaCursoId == convocado.OfertaCursoId);
        ModalidadeNaOferta? modalidade = oferta?.Modalidades.FirstOrDefault(
            item => string.Equals(item.Codigo, convocado.ModalidadeCodigo, StringComparison.Ordinal));

        return modalidade is null
            ? null
            : new GrupoDeVagasDeOrigem(oferta!.OfertaCursoId, oferta.Oferta, new ModalidadeDaConvocacao(modalidade.Codigo, modalidade.Nome));
    }

    private static FieldError Recusa(int indice, string campo, string codigo, string mensagem) =>
        new($"convocados[{indice}].{campo}", new DomainError(codigo, mensagem));
}
