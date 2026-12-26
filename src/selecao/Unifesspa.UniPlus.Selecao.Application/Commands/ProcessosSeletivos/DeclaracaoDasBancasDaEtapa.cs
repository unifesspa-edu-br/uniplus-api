namespace Unifesspa.UniPlus.Selecao.Application.Commands.ProcessosSeletivos;

using Domain.Entities;
using Domain.Enums;
using Domain.Errors;
using Domain.ProcessosSeletivos.Bancas;
using Domain.ProcessosSeletivos.Etapas;
using Domain.ValueObjects;

using Kernel.Domain.CodigosDeContrato;
using Kernel.Results;

using Unifesspa.UniPlus.Configuracao.Contracts;
using Unifesspa.UniPlus.Regras.Enums;

/// <summary>
/// Declara as bancas de uma etapa e acumula as violações da regra de deliberação de todas elas. A banca nova ou que troca de
/// tipo copia o tipo de banca do cadastro; a que continua com o mesmo tipo mantém a cópia que já tem, sem ler o cadastro.
/// </summary>
internal sealed class DeclaracaoDasBancasDaEtapa(
    LeituraMemoizada<Guid, TipoBancaView> tiposDeBanca, ModalidadesDaConvocacaoLidas modalidadesDaConvocacao, ChavesDasBancasDoProcesso chaves,
    LeituraMemoizada<ProcessoSeletivo, ContextoDoCatalogo> catalogos, ProcessoSeletivo processo)
{
    public async Task<Result<List<BancaMontada<BancaDaEtapa>>>> DeclararAsync(EtapaProcesso etapa, EtapaProcessoInput input, CancellationToken cancellationToken)
    {
        Result<List<BancaMontada<BancaDaEtapa>>> declaradas = await DeclaradasAsync(etapa, input, cancellationToken).ConfigureAwait(false);
        if (declaradas.IsFailure)
        {
            return declaradas;
        }

        etapa.DefinirBancas(declaradas.Value!.Select(static montada => montada.Banca).ToList());

        return declaradas;
    }

    private async Task<Result<List<BancaMontada<BancaDaEtapa>>>> DeclaradasAsync(EtapaProcesso etapa, EtapaProcessoInput input, CancellationToken cancellationToken)
    {
        RecusasAcumuladas<BancaMontada<BancaDaEtapa>> bancas = new();
        for (int posicao = 0; posicao < input.Bancas.Count; posicao++)
        {
            bancas.Juntar(await BancaAsync(input.Bancas, etapa.Bancas, etapa.Carater, posicao, cancellationToken).ConfigureAwait(false));
        }

        bancas.Acrescentar(IdentificadorDasBancas.Repetidos(input.Bancas.Select(static banca => banca.Id), EtapaDeclarada.ListaDasBancas, IdentificadorDasBancas.DaEtapa));

        return bancas.Resultado();
    }

    private async Task<Result<BancaMontada<BancaDaEtapa>>> BancaAsync(
        IReadOnlyList<BancaDaEtapaInput> declaradas, IReadOnlyCollection<BancaDaEtapa> gravadas, CaraterEtapa carater, int posicao, CancellationToken cancellationToken)
    {
        BancaDaEtapaInput declarada = declaradas[posicao];
        TipoDeBancaCopiado? tipo = await TipoAsync(declarada, gravadas, cancellationToken).ConfigureAwait(false);
        string banca = $"{EtapaDeclarada.ListaDasBancas}[{posicao}]";
        string citacao = CitacaoDaBancaNaLista.De([.. declaradas.Select(static banca => banca.TipoBancaId)], posicao, tipo);
        (Result<RegraDeDeliberacao?> regra, ConsequenciaDoDescumprimento? consequencia, Result<SessaoELiberacaoDaBanca> declaracoes, FieldError[] independentes) = Independentes(declarada, tipo, banca, citacao);
        Result<CompetenciaDaBancaDeclarada> modalidades = modalidadesDaConvocacao.ResolverCompetencia(declarada.ModalidadesDaConvocacao, declarada.ItensDeConferencia, banca, citacao);
        FieldError[] semantica = await ConferenciaDasCondicoesDosItensDaBanca.ConferirAsync(declarada.ItensDeConferencia, banca, catalogos, processo, cancellationToken).ConfigureAwait(false);
        FieldError[] erros = [.. TipoNaoEncontrado(tipo, banca), .. RecusaDoPapel(carater, tipo, banca), .. independentes, .. modalidades.Errors, .. semantica];
        if (tipo is null || erros.Length > 0) return Result<BancaMontada<BancaDaEtapa>>.ValidationFailure(erros);
        BancaDaEtapa bancaMontada = Nova(declarada, tipo, (regra.Value, consequencia, declaracoes.Value!), gravadas, citacao);
        return Result<BancaMontada<BancaDaEtapa>>.Success(new(bancaMontada, modalidades.Value!.ComChave(bancaMontada.Chave)));
    }

    private static (Result<RegraDeDeliberacao?> Regra, ConsequenciaDoDescumprimento? Consequencia, Result<SessaoELiberacaoDaBanca> Declaracoes, FieldError[] Erros) Independentes(
        BancaDaEtapaInput declarada, TipoDeBancaCopiado? tipo, string banca, string citacao)
    {
        Result<RegraDeDeliberacao?> regra = MontagemDaRegraDeDeliberacao.Montar(declarada.RegraDeDeliberacao, banca);
        Result<ConsequenciaDoDescumprimento?> consequencia = ConsequenciaDaAusenciaNaBanca.Ler(declarada.ConsequenciaDaAusencia, $"{banca}.consequenciaDaAusencia");
        Result<DistribuicaoDosCadastrosDaBanca> distribuicao = DistribuicaoDosCadastrosDaBanca.Criar(declarada.LimiteDeCadastrosPorAvaliador, declarada.FormaDeAtribuicaoAosAvaliadores, citacao, declarada.CriterioDeAtribuicaoDoRecurso);
        Result<BancaQueJulgaORecurso?> julgamento = DeclaracaoDaBancaQueJulgaORecurso.Ler(declarada.BancaQueJulgaORecurso);
        Result<SessaoELiberacaoDaBanca> declaracoes = ConferenciaDasDeclaracoesDaBanca.Conferir(declarada.FormaDaSessao, declarada.DeclaracaoDeParticipacao, citacao);
        return (regra, consequencia.Value, declaracoes, [.. regra.Errors, .. consequencia.Errors, .. ViolacaoDaConsequencia(tipo, consequencia.Value, banca),
            .. distribuicao.Errors.Concat(julgamento.Errors).Concat(declaracoes.Errors).Select(erro => new FieldError($"{banca}.{erro.Field}", erro.Error))]);
    }

    private BancaDaEtapa Nova(
        BancaDaEtapaInput declarada, TipoDeBancaCopiado tipo, (RegraDeDeliberacao? Regra, ConsequenciaDoDescumprimento? Consequencia, SessaoELiberacaoDaBanca Declaracoes) conferidas,
        IReadOnlyCollection<BancaDaEtapa> gravadas, string citacao)
    {
        BancaDaEtapa nova = BancaDaEtapa.Criar(gravadas.FirstOrDefault(gravada => gravada.Id == declarada.Id)?.Chave ?? chaves.Formar(tipo.Codigo.Codigo()), tipo, conferidas.Regra, declarada.Id, conferidas.Consequencia);
        nova.DeclararDistribuicaoDosCadastros(declarada.LimiteDeCadastrosPorAvaliador, declarada.FormaDeAtribuicaoAosAvaliadores, citacao, declarada.CriterioDeAtribuicaoDoRecurso);
        nova.DeclararRedesignacao(declarada.PresidenciaPodeRedesignarAnalise, declarada.PresidenciaPodeRedesignarRecurso);
        nova.DeclararBancaQueJulgaORecurso(DeclaracaoDaBancaQueJulgaORecurso.Ler(declarada.BancaQueJulgaORecurso).Value);
        nova.DeclararSessaoELiberacao(conferidas.Declaracoes.Sessao, conferidas.Declaracoes.Liberacao);
        nova.DeclararImpedimentoDeQuemAvaliou(declarada.ImpedeQuemAvaliouDeJulgarORecurso);

        return nova;
    }

    private static FieldError[] RecusaDoPapel(CaraterEtapa carater, TipoDeBancaCopiado? tipo, string banca) =>
        ConferenciaDaDeclaracaoDaEtapa.PapelDaBancaNaEtapa(carater, tipo, $"{banca}.tipoBancaId") is { } recusa ? [recusa] : [];

    private static FieldError[] TipoNaoEncontrado(TipoDeBancaCopiado? tipo, string banca) => tipo is not null ? [] :
    [
        new($"{banca}.tipoBancaId", new DomainError(
            EtapaProcessoErrorCodes.TipoBancaNaoEncontradoOuInativo,
            "O tipo de banca indicado não existe ou está desativado no cadastro.")),
    ];

    private static IReadOnlyList<FieldError> ViolacaoDaConsequencia(TipoDeBancaCopiado? tipo, ConsequenciaDoDescumprimento? consequencia, string banca) =>
        tipo is null ? [] : ConsequenciaDaAusenciaNaBanca.Violacao(tipo, consequencia, $"{banca}.consequenciaDaAusencia");

    private async Task<TipoDeBancaCopiado?> TipoAsync(
        BancaDaEtapaInput declarada, IReadOnlyCollection<BancaDaEtapa> gravadas, CancellationToken cancellationToken)
    {
        if (CopiaMantidaDaBanca.De(gravadas, declarada.Id, declarada.TipoBancaId) is { } mantida)
        {
            return mantida;
        }

        TipoBancaView? tipo = await tiposDeBanca.ObterAsync(declarada.TipoBancaId, cancellationToken).ConfigureAwait(false);

        return tipo is null ? null : CopiaDoTipoDeBanca.De(tipo);
    }
}
