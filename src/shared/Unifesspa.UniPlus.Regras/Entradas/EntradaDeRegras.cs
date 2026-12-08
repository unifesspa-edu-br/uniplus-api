namespace Unifesspa.UniPlus.Regras.Entradas;

using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Kernel.Results;

using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Regras.Errors;
using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Regras.Serializacao;
using Unifesspa.UniPlus.Regras.ValueObjects;

/// <summary>
/// A forma das regras do formulário vindas da escrita — predicado, obrigatoriedade e restrição de
/// valor —, a mesma para item e termo, no processo e no modelo. A semântica (dados citáveis, operador e valor do domínio) é conferida depois,
/// contra o catálogo.
/// </summary>
public static class EntradaDeRegras
{
    /// <summary>
    /// Se a entrada enviou condição: lista com ao menos uma cláusula, mesmo que mal formada. É o critério de presença
    /// de condição, a mesma em todo módulo que lê a entrada.
    /// </summary>
    public static bool PredicadoEnviado(IReadOnlyList<IReadOnlyList<CondicaoPrecondicaoInput>>? clausulas) =>
        clausulas is { Count: > 0 };

    /// <summary>O predicado da entrada; nulo ou sem cláusula é ausência de condição.</summary>
    public static Result<PredicadoDnf?> Predicado(IReadOnlyList<IReadOnlyList<CondicaoPrecondicaoInput>>? clausulas)
    {
        PredicadoLido lido = LerPredicado(clausulas);
        return lido.Recusas.Count == 0
            ? Result<PredicadoDnf?>.Success(lido.Completo)
            : Result<PredicadoDnf?>.ValidationFailure(lido.Recusas);
    }

    /// <summary>Lê todas as condições e conserva as posições originais para conferência.</summary>
    public static PredicadoLido LerPredicado(IReadOnlyList<IReadOnlyList<CondicaoPrecondicaoInput?>?>? clausulas) =>
        LerClausulas(clausulas).Leitura(clausulas is { Count: > 0 });

    private static CondicoesLidasDoPredicado LerClausulas(IReadOnlyList<IReadOnlyList<CondicaoPrecondicaoInput?>?>? clausulas)
    {
        CondicoesLidasDoPredicado lidas = new();
        for (int clausula = 0; clausula < (clausulas?.Count ?? 0); clausula++)
        {
            LerClausula(clausulas![clausula], clausula, lidas);
        }

        return lidas;
    }

    private static void LerClausula(IReadOnlyList<CondicaoPrecondicaoInput?>? condicoes, int clausula, CondicoesLidasDoPredicado lidas)
    {
        if (condicoes is not { Count: > 0 })
        {
            lidas.RecusarClausula(clausula, new DomainError("ClausulaDnf.ClausulaVazia", "Uma cláusula deve ter ao menos uma condição."));
            return;
        }

        LerCondicoes(condicoes, clausula, lidas);
    }

    private static void LerCondicoes(IReadOnlyList<CondicaoPrecondicaoInput?> condicoes, int clausula, CondicoesLidasDoPredicado lidas)
    {
        for (int posicao = 0; posicao < condicoes.Count; posicao++)
        {
            lidas.AcrescentarCondicao(clausula, posicao, LerCondicao(condicoes[posicao]));
        }
    }

    private static Result<CondicaoDnf> LerCondicao(CondicaoPrecondicaoInput? condicao) =>
        condicao is null
            ? Result<CondicaoDnf>.ValidationFailure([new FieldError("", new DomainError(PredicadoDnfErrorCodes.CondicaoNula, "O predicado contém uma condição nula."))])
            : CondicaoDnf.CriarInformada(condicao.Dado, condicao.Operador, condicao.Valor);

    /// <summary>Confere o tipo e a presença do predicado na forma enviada.</summary>
    public static bool ObrigatoriedadeTemFormaValida(string? token, bool predicadoEnviado) =>
        CatalogoDe<TipoObrigatoriedade>.TentarObter(token, out TipoObrigatoriedade tipo)
        && (tipo == TipoObrigatoriedade.Quando) == predicadoEnviado;

    /// <summary>
    /// A obrigatoriedade do token e do predicado: <c>SEMPRE</c> e <c>NUNCA</c> sem predicado,
    /// <c>QUANDO</c> com ele; qualquer outra combinação é <see langword="null"/>, e quem chama
    /// recusa com o código da sua entidade.
    /// </summary>
    public static Obrigatoriedade? Obrigatoriedade(string? token, PredicadoDnf? predicado) =>
        CatalogoDe<TipoObrigatoriedade>.TentarObter(token, out TipoObrigatoriedade tipo)
            ? Formularios.Obrigatoriedade.DaForma(tipo, predicado)
            : null;

    /// <summary>
    /// O impedimento da entrada; nulo quando o campo não tem. A condição é obrigatória; a mensagem e
    /// as cláusulas sobre o próprio campo são conferidas pela forma do item.
    /// </summary>
    public static Result<Impedimento?> Impedimento(ImpedimentoInput? input) => LerImpedimento(input).Montado;

    /// <summary>O impedimento montado e as condições disponíveis para conferência.</summary>
    public static (Result<Impedimento?> Montado, ImpedimentoLido? Enviado) LerImpedimento(ImpedimentoInput? input)
    {
        if (input is null)
        {
            return (Result<Impedimento?>.Success(null), null);
        }

        PredicadoLido quando = LerPredicado(input.Quando);
        Result<Impedimento?> montado = quando.Recusas.Count > 0
            ? Result<Impedimento?>.ValidationFailure(quando.Recusas)
            : ImpedimentoSobre(quando.Completo, input.Mensagem);
        return (montado, new ImpedimentoLido(quando.ParaAConferencia, input.Mensagem));
    }

    private static Result<Impedimento?> ImpedimentoSobre(PredicadoDnf? condicao, string? mensagem) =>
        condicao is null
            ? Result<Impedimento?>.Failure(new DomainError(
                ItemFormularioErrorCodes.ImpedimentoSemCondicao, "O impedimento tem a condição sobre a resposta do campo."))
            : Result<Impedimento?>.Success(new Formularios.Impedimento(condicao, FormaDoItem.TextoOpcional(mensagem) ?? string.Empty));

    /// <summary>O impedimento na forma da entrada; nulo quando o campo não tem.</summary>
    public static ImpedimentoInput? ParaEntrada(Formularios.Impedimento? impedimento) =>
        impedimento is null ? null : new(ParaEntrada(impedimento.Quando), impedimento.Mensagem);

    /// <summary>A restrição de valor da entrada, pelo tipo; os valores e dados citados são conferidos depois.</summary>
    public static Result<RestricaoValor> Restricao(RestricaoValorInput? input)
    {
        if (input is null)
        {
            return Result<RestricaoValor>.Failure(new DomainError(
                RestricaoValorErrorCodes.TipoDesconhecido, "A restrição de valor é nula."));
        }

        return PorTipo(input);
    }

    private static Result<RestricaoValor> PorTipo(RestricaoValorInput input)
    {
        IReadOnlyList<string> dados = input.Dados ?? [];
        return RestricoesDeValor.TipoDeclarado(input.Tipo) switch
        {
            TipoRestricaoValor.FaixaNumerica => RestricoesDeValor.Faixa(input.Minimo, input.Maximo),
            TipoRestricaoValor.TamanhoTexto => LerTamanhoDeTexto(input.Minimo, input.Maximo),
            TipoRestricaoValor.OpcoesPermitidas => Opcoes(input.Entradas),
            TipoRestricaoValor.OpcoesDasRespostas => RestricoesDeValor.DasRespostas(dados),
            TipoRestricaoValor.MunicipiosDaUf => RestricoesDeValor.DaUf(dados),
            TipoRestricaoValor.FaixaDeData => RestricoesDeValor.FaixaDeDataLida(Limite(input.DataMinima), Limite(input.DataMaxima)),
            _ => TipoDeRestricaoDesconhecido(),
        };
    }

    private static Result<RestricaoValor> TipoDeRestricaoDesconhecido() =>
        Result<RestricaoValor>.Failure(new DomainError(
            RestricaoValorErrorCodes.TipoDesconhecido,
            "O tipo da restrição é FAIXA_NUMERICA, TAMANHO_TEXTO, OPCOES_PERMITIDAS, OPCOES_DAS_RESPOSTAS, MUNICIPIOS_DA_UF ou FAIXA_DE_DATA."));

    private static Result<RestricaoValor> LerTamanhoDeTexto(decimal? minimo, decimal? maximo) =>
        RestricaoValorJson.Inteiro(minimo, out int? tamanhoMinimo) && RestricaoValorJson.Inteiro(maximo, out int? tamanhoMaximo)
            ? RestricoesDeValor.Tamanho(tamanhoMinimo, tamanhoMaximo)
            : Result<RestricaoValor>.Failure(new DomainError(
                RestricaoValorErrorCodes.LimitesIncoerentes, "Os limites de tamanho de texto são números inteiros."));

    private static Result<LimiteDeData>? Limite(LimiteDeDataInput? input) =>
        input is null ? null : RestricoesDeValor.Limite(input.Ancora, input.Data, input.Anos, input.Dias);

    /// <summary>
    /// O envio que a simulação supõe; nulo quando ela não o informa. O instante ausente ou nulo é recusado como
    /// obrigatório, junto da zona que a base de fusos do ambiente não reconhece. O instante que fica perto demais
    /// das pontas do calendário, como o primeiro dele, para os limites da faixa de data se contarem dele é recusado
    /// no instante, e só quando o instante e a zona foram lidos, porque o dia do envio depende dos dois.
    /// </summary>
    public static Result<EnvioDasRespostas?> Envio(EnvioSimuladoInput? input)
    {
        if (input is null)
        {
            return Result<EnvioDasRespostas?>.Success(null);
        }

        TimeZoneInfo? fuso = Fuso(input.Fuso);
        EnvioDasRespostas? envio = input.Instante is { } instante && fuso is not null ? new EnvioDasRespostas(instante, fuso) : null;
        List<FieldError> recusas = [.. RecusasDoEnvio(input, fuso, envio)];

        return recusas.Count == 0 ? Result<EnvioDasRespostas?>.Success(envio) : Result<EnvioDasRespostas?>.ValidationFailure(recusas);
    }

    private static IEnumerable<FieldError> RecusasDoEnvio(EnvioSimuladoInput input, TimeZoneInfo? fuso, EnvioDasRespostas? envio)
    {
        if (RecusaDoInstante(input.Instante, envio) is { } recusaDoInstante)
        {
            yield return new("envio.instante", recusaDoInstante);
        }

        if (fuso is null)
        {
            yield return new("envio.fuso", new DomainError(
                FormularioPortavelErrorCodes.FusoDoEnvioDesconhecido, $"A zona '{input.Fuso}' do envio não é reconhecida."));
        }
    }

    private static DomainError? RecusaDoInstante(DateTimeOffset? instante, EnvioDasRespostas? envio) => instante switch
    {
        null => new DomainError(CodigosDeValidacao.Obrigatorio, "Informe o instante do envio."),
        _ when envio is not null && !LimiteDeData.ComportaOsDeslocamentos(envio.Dia) => new DomainError(
            FormularioPortavelErrorCodes.InstanteDoEnvioForaDoCalendario,
            "O instante do envio fica fora do calendário que os limites da faixa de data alcançam."),
        _ => null,
    };

    private static TimeZoneInfo? Fuso(string? zona)
    {
        if (string.IsNullOrWhiteSpace(zona))
        {
            return null;
        }

        try
        {
            return TimeZoneInfo.FindSystemTimeZoneById(zona);
        }
        catch (Exception excecao) when (excecao is TimeZoneNotFoundException or InvalidTimeZoneException)
        {
            return null;
        }
    }

    /// <summary>O limite da faixa de data na forma da entrada; nulo quando o limite falta.</summary>
    public static LimiteDeDataInput? ParaEntrada(LimiteDeData? limite) => limite switch
    {
        null => null,
        { Ancora: AncoraDoLimiteDeData.DataFixa } => new(RestricaoValorJson.AncoraDataFixa, Data: limite.Data),
        _ => new(RestricaoValorJson.AncoraEnvio, Anos: limite.Anos, Dias: limite.Dias),
    };

    private static readonly DomainError ValoresObrigatorios = new(CodigosDeValidacao.Obrigatorio, "Informe os valores do grupo de opções.");

    private static Result<RestricaoValor> Opcoes(IReadOnlyList<OpcoesCondicionadasInput>? entradas)
    {
        RecusasDoElemento recusas = new();
        List<(PredicadoDnf? Quando, IReadOnlyCollection<string> Valores)> lidas = recusas.Lista(entradas, "entradas", GrupoDeOpcoes);

        return recusas.ConferidoPor(() => RestricoesDeValor.Opcoes(lidas));
    }

    private static Result<(PredicadoDnf? Quando, IReadOnlyCollection<string> Valores)> GrupoDeOpcoes(OpcoesCondicionadasInput? entrada)
    {
        if (entrada is null)
        {
            return Result<(PredicadoDnf? Quando, IReadOnlyCollection<string> Valores)>.Failure(new DomainError(
                RestricaoValorErrorCodes.OpcoesVazias, "As opções permitidas contêm um grupo nulo."));
        }

        RecusasDoElemento recusas = new();
        recusas.Recusar(RecusaDosValores(entrada.Valores), "valores");
        Result<PredicadoDnf?> lido = Predicado(entrada.Quando);
        recusas.Parte(lido, "quando");

        return recusas.Montado<(PredicadoDnf? Quando, IReadOnlyCollection<string> Valores)>(() => (lido.Value, entrada.Valores!));
    }

    private static DomainError? RecusaDosValores(IReadOnlyCollection<string>? valores) =>
        valores is null ? ValoresObrigatorios : RestricoesDeValor.RecusaDosValoresDoGrupo(valores);

    /// <summary>Os grupos disponíveis das restrições que não foram montadas.</summary>
    public static IReadOnlyList<GrupoDeOpcoesLido> GruposDasOpcoesRecusadas(
        IReadOnlyList<RestricaoValorInput?>? entradas, IReadOnlyList<RestricaoValor?> restricoes) =>
        [.. (entradas ?? []).SelectMany((entrada, indice) => restricoes[indice] is null
            ? GruposDeOpcoesLidos(entrada, indice) : [])];

    /// <summary>Os grupos disponíveis para conferência de uma restrição recusada.</summary>
    public static IReadOnlyList<GrupoDeOpcoesLido> GruposDeOpcoesLidos(RestricaoValorInput? input, int restricao) =>
        RestricoesDeValor.TipoDeclarado(input?.Tipo) != TipoRestricaoValor.OpcoesPermitidas || input?.Entradas is null
            ? []
            : [.. input.Entradas.Select((grupo, indice) => (grupo, indice))
                .Where(static par => par.grupo is not null)
                .Select(par => GrupoLido(par.grupo!, restricao, par.indice))];

    private static GrupoDeOpcoesLido GrupoLido(OpcoesCondicionadasInput entrada, int restricao, int indice) =>
        new(restricao, indice, LerPredicado(entrada.Quando).ParaAConferencia,
            RecusaDosValores(entrada.Valores) is null ? entrada.Valores : null);

    /// <summary>
    /// O predicado na forma da entrada — o OU de cláusulas, cada uma o E de condições —, para a
    /// leitura que volta à edição; nulo quando não há condição.
    /// </summary>
    public static IReadOnlyList<IReadOnlyList<CondicaoPrecondicaoInput>>? ParaEntrada(PredicadoDnf? predicado) =>
        predicado is null ? null : ClausulasNaEntrada(predicado);

    /// <summary>As cláusulas do predicado na forma da entrada; o predicado sem cláusula vira a lista vazia.</summary>
    public static IReadOnlyList<IReadOnlyList<CondicaoPrecondicaoInput>> ClausulasNaEntrada(PredicadoDnf predicado)
    {
        ArgumentNullException.ThrowIfNull(predicado);
        return [.. predicado.Clausulas.Select(static c => (IReadOnlyList<CondicaoPrecondicaoInput>)
            [.. c.Condicoes.Select(static k => new CondicaoPrecondicaoInput(k.Dado, k.Operador.Codigo(), k.Valor))])];
    }

    /// <summary>O token da obrigatoriedade; o predicado do <c>QUANDO</c> vai à parte (<see cref="ParaEntrada(PredicadoDnf?)"/>).</summary>
    public static string ParaEntrada(Formularios.Obrigatoriedade obrigatoriedade)
    {
        ArgumentNullException.ThrowIfNull(obrigatoriedade);
        return obrigatoriedade.Tipo.Codigo();
    }

    /// <summary>
    /// A apresentação da entrada com o tipo de campo já lido. A entrada ausente e o rótulo ausente ficam sem
    /// texto, e a recusa deles é da forma do item.
    /// </summary>
    public static ApresentacaoDoCampo Apresentacao(ApresentacaoDoCampoInput? entrada, TipoDeCampo tipoDeCampo) =>
        new(entrada?.Rotulo ?? string.Empty, tipoDeCampo, entrada?.Ajuda, entrada?.PedirConfirmacao ?? false);

    /// <summary>A obrigatoriedade na forma da entrada: o token e, quando há, o predicado.</summary>
    public static ObrigatoriedadeInput ObrigatoriedadeNaEntrada(Formularios.Obrigatoriedade obrigatoriedade)
    {
        ArgumentNullException.ThrowIfNull(obrigatoriedade);
        return new(ParaEntrada(obrigatoriedade), ParaEntrada(obrigatoriedade.Predicado));
    }

    /// <summary>As ocorrências na forma da entrada.</summary>
    public static OcorrenciasDoGrupoInput ParaEntrada(OcorrenciasDoGrupo ocorrencias)
    {
        ArgumentNullException.ThrowIfNull(ocorrencias);
        return new(ocorrencias.Minimo, ocorrencias.IncluiCandidato, ocorrencias.Maximo);
    }

    /// <summary>A exibição e a obrigatoriedade na forma da entrada: a obrigatoriedade leva o token e, quando há, o predicado.</summary>
    public static ExibicaoEObrigatoriedadeInput ParaEntrada(ExibicaoEObrigatoriedade regras)
    {
        ArgumentNullException.ThrowIfNull(regras);
        return new(ObrigatoriedadeNaEntrada(regras.Obrigatoriedade), ParaEntrada(regras.Exibicao));
    }

    /// <summary>A apresentação do campo na forma da entrada, com o tipo de campo no código canônico.</summary>
    public static ApresentacaoDoCampoInput ParaEntrada(ApresentacaoDoCampo apresentacao)
    {
        ArgumentNullException.ThrowIfNull(apresentacao);
        return new(apresentacao.Rotulo, apresentacao.TipoDeCampo.Codigo(), apresentacao.Ajuda, apresentacao.PedirConfirmacao);
    }

    /// <summary>As regras do campo na forma da entrada: a obrigatoriedade leva o token e, quando há, o predicado.</summary>
    public static RegrasDoCampoInput ParaEntrada(RegrasDoCampo regras)
    {
        ArgumentNullException.ThrowIfNull(regras);
        return new(
            ObrigatoriedadeNaEntrada(regras.Obrigatoriedade),
            ParaEntrada(regras.Exibicao),
            [.. regras.Restricoes.Select(ParaEntrada)],
            ParaEntrada(regras.Impedimento));
    }

    /// <summary>A restrição de valor na forma da entrada.</summary>
    public static RestricaoValorInput ParaEntrada(RestricaoValor restricao)
    {
        ArgumentNullException.ThrowIfNull(restricao);
        string tipo = restricao.Tipo.Codigo();
        return restricao switch
        {
            FaixaNumerica faixa => new(tipo, faixa.Minimo, faixa.Maximo),
            TamanhoTexto tamanho => new(tipo, tamanho.Minimo, tamanho.Maximo),
            OpcoesPermitidas opcoes => new(tipo, Entradas: [.. opcoes.Entradas.Select(static e =>
                new OpcoesCondicionadasInput([.. e.Valores.Order(StringComparer.Ordinal)], ParaEntrada(e.Quando)))]),
            OpcoesDasRespostas respostas => new(tipo, Dados: respostas.Dados),
            MunicipiosDaUf daUf => new(tipo, Dados: [daUf.DadoUf]),
            FaixaDeData faixaDeData => new(tipo, DataMinima: ParaEntrada(faixaDeData.Minima), DataMaxima: ParaEntrada(faixaDeData.Maxima)),
            _ => throw new ArgumentOutOfRangeException(nameof(restricao), restricao.Tipo, "Restrição de valor fora do vocabulário."),
        };
    }
}
