namespace Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Domain.Errors;

public sealed record OpcoesDeCursoDaInscricao
{
    private const string CampoDaOferta = "ofertaCursoId";
    private const string CampoDaSegundaOpcao = "ofertaCursoSegundaOpcaoId";
    private const string CampoDaListaDeEspera = "ofertaCursoListaDeEsperaId";

    private OpcoesDeCursoDaInscricao(Guid? primeira, Guid? segunda, Guid? listaDeEspera)
    {
        Primeira = primeira;
        Segunda = segunda;
        ListaDeEspera = listaDeEspera;
    }

    public Guid? Primeira { get; }
    public Guid? Segunda { get; }
    public Guid? ListaDeEspera { get; }

    public static OpcoesDeCursoDaInscricao Reidratar(Guid? primeira, Guid? segunda, Guid? listaDeEspera = null) => new(primeira, segunda, listaDeEspera);

    public static Result<OpcoesDeCursoDaInscricao> Escolher(Guid? primeira, Guid? segunda, RespostasAdmitidas admitidas)
    {
        ArgumentNullException.ThrowIfNull(admitidas);
        OpcoesDeCursoDaInscricao opcoes = new(primeira, segunda, null);
        IReadOnlyList<FieldError> recusas = [.. opcoes.RecusasAoSalvar(admitidas)];
        return recusas.Count > 0
            ? Result<OpcoesDeCursoDaInscricao>.ValidationFailure(recusas)
            : Result<OpcoesDeCursoDaInscricao>.Success(opcoes);
    }

    public IEnumerable<FieldError> RecusasAoSalvar(RespostasAdmitidas admitidas)
    {
        ArgumentNullException.ThrowIfNull(admitidas);
        return RecusasDaPrimeira(admitidas).Concat(RecusasDaSegunda(admitidas)).Concat(RecusasDaListaDeEspera(admitidas, false));
    }

    public IEnumerable<FieldError> RecusasAoEnviar(RespostasAdmitidas admitidas, OpcoesDeCursoDaInscricao? enviadas)
    {
        ArgumentNullException.ThrowIfNull(admitidas);
        return RecusasDaPrimeiraAoEnviar(admitidas).Concat(RecusasDaSegundaAoEnviar(admitidas)).Concat(RecusasDaListaDeEsperaAoEnviar(admitidas, enviadas));
    }

    private IEnumerable<FieldError> RecusasDaPrimeira(RespostasAdmitidas admitidas) =>
        Primeira is { } escolhida && !admitidas.OfertasDeCurso.Contains(escolhida)
            ? [new FieldError(CampoDaOferta, new DomainError(InscricaoErrorCodes.OfertaForaDoProcesso,
                "A oferta de curso escolhida não é deste processo seletivo."))]
            : [];

    private IEnumerable<FieldError> RecusasDaPrimeiraAoEnviar(RespostasAdmitidas admitidas) =>
        Primeira is null && admitidas.OfertasDeCurso.Count > 0
            ? [new FieldError(CampoDaOferta, new DomainError(InscricaoErrorCodes.OfertaObrigatoria,
                "Escolha a oferta de curso para enviar a inscrição."))]
            : RecusasDaPrimeira(admitidas);

    private IEnumerable<FieldError> RecusasDaSegunda(RespostasAdmitidas admitidas)
    {
        if (Segunda is not { } outra)
        {
            return [];
        }

        if (admitidas.OpcoesDeCurso.Numero < 2)
        {
            return [new FieldError(CampoDaSegundaOpcao, new DomainError(InscricaoErrorCodes.SegundaOpcaoNaoAdmitida,
                "Este processo seletivo admite uma só opção de curso. Retire a 2ª opção."))];
        }

        return RecusasDaSegundaAdmitida(outra, admitidas);
    }

    private IEnumerable<FieldError> RecusasDaSegundaAdmitida(Guid outra, RespostasAdmitidas admitidas)
    {
        if (outra == Primeira)
        {
            yield return new FieldError(CampoDaSegundaOpcao, new DomainError(InscricaoErrorCodes.SegundaOpcaoIgualAPrimeira,
                "A 2ª opção de curso tem de ser diferente da 1ª."));
        }

        if (!admitidas.OfertasDeCurso.Contains(outra))
        {
            yield return new FieldError(CampoDaSegundaOpcao, new DomainError(InscricaoErrorCodes.OfertaForaDoProcesso,
                "A oferta de curso escolhida não é deste processo seletivo."));
        }
    }

    private IEnumerable<FieldError> RecusasDaSegundaAoEnviar(RespostasAdmitidas admitidas)
    {
        foreach (FieldError recusa in RecusasDaSegunda(admitidas))
        {
            yield return recusa;
        }

        if (Segunda is not null && Primeira is null && admitidas.OpcoesDeCurso.Numero >= 2)
        {
            yield return new FieldError(CampoDaSegundaOpcao, new DomainError(InscricaoErrorCodes.SegundaOpcaoSemPrimeira,
                "Escolha a 1ª opção de curso antes da 2ª, ou retire a 2ª opção."));
        }
    }

    // Inscrição já enviada sem a escolha continua corrigível enquanto as opções de curso não mudam.
    private IEnumerable<FieldError> RecusasDaListaDeEsperaAoEnviar(RespostasAdmitidas admitidas, OpcoesDeCursoDaInscricao? enviadas) =>
        ListaDeEspera is null && admitidas.OpcoesDeCurso.IndicaCursoDaListaDeEspera
            && admitidas.OfertasDeCurso.Count > 0 && this != enviadas
            ? [new FieldError(CampoDaListaDeEspera, new DomainError(InscricaoErrorCodes.ListaDeEsperaObrigatoria,
                "Este processo seletivo pede que você escolha o curso da lista de espera. Escolha o curso da 1ª ou o da 2ª opção para enviar a inscrição."))]
            : RecusasDaListaDeEspera(admitidas, true);

    private IEnumerable<FieldError> RecusasDaListaDeEspera(RespostasAdmitidas admitidas, bool aoEnviar)
    {
        if (ListaDeEspera is not { } indicada)
        {
            return [];
        }

        if (!admitidas.OpcoesDeCurso.IndicaCursoDaListaDeEspera)
        {
            return [new FieldError(CampoDaListaDeEspera, new DomainError(InscricaoErrorCodes.ListaDeEsperaNaoPrevista,
                "Este processo seletivo não pede que você indique o curso da lista de espera. Retire essa escolha."))];
        }

        return ListaDeEsperaAdmissivel(indicada, admitidas, aoEnviar) ? [] :
            [new FieldError(CampoDaListaDeEspera, new DomainError(InscricaoErrorCodes.ListaDeEsperaForaDasOpcoes,
                "O curso da lista de espera precisa ser o da 1ª ou o da 2ª opção de curso escolhida. Escolha um deles ou retire a indicação."))];
    }

    private bool ListaDeEsperaAdmissivel(Guid indicada, RespostasAdmitidas admitidas, bool aoEnviar)
    {
        if (Primeira is not null)
        {
            return indicada == Primeira || indicada == Segunda;
        }

        return indicada == Segunda && (aoEnviar ? RecusasDaSegundaAoEnviar(admitidas) : RecusasDaSegunda(admitidas)).Any();
    }

    public OpcoesDeCursoDaInscricao AdmitidasNaVersao(RespostasAdmitidas admitidas)
    {
        ArgumentNullException.ThrowIfNull(admitidas);
        Guid? primeira = Primeira is { } oferta && admitidas.OfertasDeCurso.Contains(oferta) ? oferta : null;
        Guid? segunda = SegundaAdmissivel(primeira, Segunda, admitidas) ? Segunda : null;
        Guid? espera = admitidas.OpcoesDeCurso.IndicaCursoDaListaDeEspera && ListaDeEspera is { } indicada
            && (indicada == primeira || indicada == segunda) ? indicada : null;
        return new(primeira, segunda, espera);
    }

    public static bool SegundaAdmissivel(Guid? primeira, Guid? segunda, RespostasAdmitidas admitidas)
    {
        ArgumentNullException.ThrowIfNull(admitidas);
        return segunda is not null && primeira is { } escolhida && admitidas.OfertasDeCurso.Contains(escolhida)
            && !new OpcoesDeCursoDaInscricao(primeira, segunda, null).RecusasAoSalvar(admitidas)
                .Any(static r => r.Field == CampoDaSegundaOpcao);
    }
}
