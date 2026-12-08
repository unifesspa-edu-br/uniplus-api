namespace Unifesspa.UniPlus.Selecao.Application.Commands.ProcessosSeletivos;

using Domain.Entities;
using Domain.ProcessosSeletivos.HomologacaoDasInscricoes;

using Kernel.Results;

using Unifesspa.UniPlus.Regras.Entradas;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Regras.Services;
using Unifesspa.UniPlus.Regras.ValueObjects;

/// <summary>
/// Monta a regra de homologação das inscrições que uma fase declara: cada condição pelas recusas do domínio, e o
/// enquadramento da condição contra o vocabulário de dados. As recusas se acumulam por posição de entrada (ADR-0125), cada
/// uma no campo da regra que a causou. O vocabulário é lido uma vez por edição, e só quando alguma condição tem enquadramento.
/// </summary>
internal sealed class MontagemDaRegraDeHomologacao(
    LeituraMemoizada<ProcessoSeletivo, ContextoDoCatalogo> catalogos, ProcessoSeletivo processo)
{
    private const string CondicaoNaoConferida = "Não foi possível conferir a condição informada.";

    /// <summary>
    /// A regra da fase com as alternativas que passaram, e as recusas das demais; a fase que não a declara não homologa,
    /// e a regra é nula. A regra montada com recusas serve só para o domínio julgar o resto dela, como o resultado
    /// que aponta: quem a recebe não a grava enquanto houver recusa.
    /// </summary>
    public async Task<(RegraDeHomologacaoDasInscricoes? Regra, IReadOnlyList<FieldError> Recusas)> MontarAsync(
        RegraDeHomologacaoInput? declarada, string campo, CancellationToken cancellationToken)
    {
        if (declarada is null)
        {
            return (null, []);
        }

        MontadosEmLista<AlternativaDeCondicoes> alternativas = await AlternativasAsync(declarada.Alternativas ?? [], campo, cancellationToken)
            .ConfigureAwait(false);
        return (RegraDeHomologacaoDasInscricoes.Declarar(declarada.ResultadoAtoCodigo, alternativas.Itens), alternativas.Recusas);
    }

    private async Task<MontadosEmLista<AlternativaDeCondicoes>> AlternativasAsync(
        IReadOnlyList<AlternativaDeCondicoesInput> declaradas, string campoDaRegra, CancellationToken cancellationToken)
    {
        MontadosEmLista<AlternativaDeCondicoes> montadas = new();
        for (int posicao = 0; posicao < declaradas.Count; posicao++)
        {
            montadas.Somar(await AlternativaAsync(declaradas[posicao], $"{campoDaRegra}.alternativas[{posicao}]", cancellationToken).ConfigureAwait(false));
        }

        return montadas;
    }

    private async Task<Result<AlternativaDeCondicoes>> AlternativaAsync(
        AlternativaDeCondicoesInput declarada, string campo, CancellationToken cancellationToken)
    {
        Result<List<CondicaoDeHomologacao>> condicoes = await CondicoesAsync(declarada.Condicoes ?? [], $"{campo}.condicoes", cancellationToken)
            .ConfigureAwait(false);
        return condicoes.IsFailure
            ? Result<AlternativaDeCondicoes>.ValidationFailure(condicoes.Errors)
            : NoCampo(AlternativaDeCondicoes.Declarar(condicoes.Value!), campo);
    }

    private async Task<Result<List<CondicaoDeHomologacao>>> CondicoesAsync(
        IReadOnlyList<CondicaoDeHomologacaoInput> declaradas, string campoDasCondicoes, CancellationToken cancellationToken)
    {
        MontadosEmLista<CondicaoDeHomologacao> montadas = new();
        for (int posicao = 0; posicao < declaradas.Count; posicao++)
        {
            montadas.Somar(await CondicaoAsync(declaradas[posicao], $"{campoDasCondicoes}[{posicao}]", cancellationToken).ConfigureAwait(false));
        }

        return montadas.Resultado();
    }

    // O enquadramento recusado não impede o julgamento do resto da condição: tipo, edição e motivo são independentes dele.
    private async Task<Result<CondicaoDeHomologacao>> CondicaoAsync(
        CondicaoDeHomologacaoInput declarada, string campo, CancellationToken cancellationToken)
    {
        Result<PredicadoDnf?> enquadramento = await EnquadramentoAsync(declarada.Enquadramento, cancellationToken).ConfigureAwait(false);
        return NoCampo(CondicaoDeHomologacao.DeclararComOEnquadramentoRecebido(
            declarada.Tipo, declarada.EdicaoDoExame, declarada.MotivoDesfavoravelCodigo, enquadramento), campo);
    }

    private async Task<Result<PredicadoDnf?>> EnquadramentoAsync(
        IReadOnlyList<IReadOnlyList<CondicaoPrecondicaoInput>>? clausulas, CancellationToken cancellationToken)
    {
        if (clausulas is { Count: 0 })
        {
            return Result<PredicadoDnf?>.Success(PredicadoDnf.SemClausula);
        }

        PredicadoLido lido = EntradaDeRegras.LerPredicado(clausulas);
        Result<PredicadoDnf?> predicado = lido.Recusas.Count > 0
            ? RecusasDoEnquadramento(lido.Recusas) : Result<PredicadoDnf?>.Success(lido.Completo);
        return lido.ParaAConferencia is null || (predicado.IsFailure && lido.ParaAConferencia.NasPosicoes.Count == 0)
            ? predicado
            : await ConferirEnquadramentoAsync(predicado, lido.ParaAConferencia, cancellationToken).ConfigureAwait(false);
    }

    private async Task<Result<PredicadoDnf?>> ConferirEnquadramentoAsync(
        Result<PredicadoDnf?> predicado, PredicadoDnf enquadramento, CancellationToken cancellationToken)
    {
        ContextoDoCatalogo catalogo = (await catalogos.ObterAsync(processo, cancellationToken).ConfigureAwait(false))!;
        IReadOnlyList<RecusaDaCondicao> recusas = PredicadoDnfValidador.ConferirCondicoes(enquadramento, catalogo.Vocabulario, null, catalogo.DominiosDinamicos);
        IReadOnlyCollection<string> modalidades = VocabularioDeDados.ComValoresDeModalidade(catalogo.Dados.Values).Codigos;
        return recusas.Count == 0 ? predicado : Result<PredicadoDnf?>.ValidationFailure([.. predicado.Errors, .. recusas.Select(recusa =>
            RecusaDoEnquadramento(recusa.NoPredicado, recusa.TipoEsperado,
                modalidades.Any(codigo => recusa.NaCondicao.Origem?.StartsWith($"{codigo}=", StringComparison.Ordinal) == true)))]);
    }

    private static Result<PredicadoDnf?> RecusasDoEnquadramento(IReadOnlyList<FieldError> erros, TipoDeValorEsperado? tipoEsperado = null, bool modalidade = false) =>
        Result<PredicadoDnf?>.ValidationFailure([.. erros.Select(erro => RecusaDoEnquadramento(erro, tipoEsperado, modalidade))]);

    private static FieldError RecusaDoEnquadramento(FieldError erro, TipoDeValorEsperado? tipoEsperado, bool modalidade) =>
        new(erro.Field, new DomainError(erro.Error.Code, modalidade && erro.Error.Code == "PredicadoDnf.ValorForaDoDominio"
            ? erro.Error.Message : MensagemDaRecusa(erro.Error.Code, tipoEsperado)), erro.Origem);

    private static string MensagemDaRecusa(string codigo, TipoDeValorEsperado? tipoEsperado) => codigo.StartsWith("CondicaoDnf.", StringComparison.Ordinal)
        ? MensagemDaForma(codigo) : codigo == "PredicadoDnf.ValorIncompativelComTipo" ? MensagemDoTipo(tipoEsperado) : MensagemDoCatalogo(codigo);

    internal static string MensagemDaForma(string codigo) =>
        MensagensDoEnquadramento.DoDefeitoDeForma(codigo) ?? CondicaoNaoConferida;

    private static string MensagemDoTipo(TipoDeValorEsperado? tipo) => tipo switch
    {
        TipoDeValorEsperado.VerdadeiroOuFalso => "Informe verdadeiro ou falso.",
        TipoDeValorEsperado.NumeroInteiro => "Informe um número inteiro.",
        TipoDeValorEsperado.Texto => "Informe um texto.",
        TipoDeValorEsperado.ListaDeTextos => "Informe uma lista de textos.",
        _ => "O valor informado não tem o tipo esperado para o dado.",
    };

    private static string MensagemDoCatalogo(string codigo) => codigo switch
    {
        "ClausulaDnf.ClausulaVazia" => "Cada cláusula deve ter ao menos uma condição.",
        "PredicadoDnf.CondicaoNula" => "Informe a condição.",
        "PredicadoDnf.DadoDesconhecido" => "O dado informado não está cadastrado.",
        "PredicadoDnf.DadoNaoColetadoPeloProcesso" => "O dado informado não é coletado por este processo.",
        "PredicadoDnf.OperadorIncompativelComDominio" => "O operador não é compatível com o dado informado.",
        "PredicadoDnf.ValorForaDoDominio" => "O valor informado não está entre os valores permitidos para o dado.",
        "PredicadoDnf.ValorIncompativelComTipo" => "O valor informado não tem o tipo esperado para o dado.",
        _ => CondicaoNaoConferida,
    };

    // A recusa do domínio fala o campo dentro do que ela declarou; a montagem o localiza no corpo do pedido.
    private static Result<T> NoCampo<T>(Result<T> declarado, string campo) => declarado.IsSuccess
        ? declarado
        : Result<T>.ValidationFailure([.. declarado.Errors.Select(erro => erro.NoCaminhoDoItem(campo))]);

    /// <summary>Os itens que passaram na declaração e as recusas dos demais, acumuladas na ordem da entrada.</summary>
    private sealed class MontadosEmLista<T>
    {
        private readonly List<T> _itens = [];
        private readonly List<FieldError> _recusas = [];

        public IReadOnlyList<T> Itens => _itens;

        public IReadOnlyList<FieldError> Recusas => _recusas;

        public void Somar(Result<T> montado)
        {
            if (montado.IsSuccess)
            {
                _itens.Add(montado.Value!);
                return;
            }

            _recusas.AddRange(montado.Errors);
        }

        public Result<List<T>> Resultado() => _recusas.Count > 0
            ? Result<List<T>>.ValidationFailure(_recusas)
            : Result<List<T>>.Success(_itens);
    }
}
