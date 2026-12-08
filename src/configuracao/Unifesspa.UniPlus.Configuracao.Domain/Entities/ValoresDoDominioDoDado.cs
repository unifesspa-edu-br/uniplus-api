namespace Unifesspa.UniPlus.Configuracao.Domain.Entities;

using Unifesspa.UniPlus.Configuracao.Domain.Errors;
using Unifesspa.UniPlus.Kernel.Results;

/// <summary>
/// As operações sobre a lista de valores de domínio de um dado categórico do administrador (ADR-0116):
/// adicionar, corrigir, reordenar e ativar ou desativar. As conferências são de
/// <see cref="ConferenciaDosValoresDoDado"/>; esta parte grava na lista do dado e reinicia a
/// aprovação, e o dado segue dono da lista.
/// </summary>
internal sealed class ValoresDoDominioDoDado(DadoCandidato dado, List<DadoValorDominio> valores)
{
    private static readonly DomainError ValorNaoEncontrado =
        new(DadoValorDominioErrorCodes.NaoEncontrado, "Valor de domínio não encontrado neste dado.");

    private static readonly DomainError JaAtivo = new(DadoValorDominioErrorCodes.JaAtivo, "O valor já está ativo.");
    private static readonly DomainError JaDesativado = new(DadoValorDominioErrorCodes.JaDesativado, "O valor já está desativado.");

    internal Result Adicionar(string codigo, string? descricao, int? ordem, bool ativo, string? orientacao)
    {
        if (RecusaDeEstado() is { } recusa)
        {
            return Result.Failure(recusa);
        }

        Result<NovoValorDoDado> novo = ConferenciaDosValoresDoDado.ConferirNovo(codigo, descricao, orientacao, ordem, dado.Origem, CodigosDosValores);
        if (novo.IsFailure)
        {
            return Result.ValidationFailure(novo.Errors);
        }

        valores.Add(DadoValorDominio.Criar(dado.Id, novo.Value.Codigo, novo.Value.Textos.Descricao, novo.Value.Ordem, ativo, novo.Value.Textos.Orientacao));
        dado.Aprovacao.AoEditarItem(protecaoMudou: false);
        return Result.Success();
    }

    internal Result Corrigir(string codigo, string? descricao, string? orientacao)
    {
        Result<TextosDoValor> textos = ConferenciaDosValoresDoDado.ConferirTextos(dado.Origem, descricao, orientacao);
        Result<DadoValorDominio> alvo = ValorEditavel(codigo);
        List<FieldError> erros = [.. textos.Errors];
        if (alvo.IsFailure)
        {
            erros.Add(new FieldError(null, alvo.Error!));
        }
        if (erros.Count > 0)
        {
            return Result.ValidationFailure(erros);
        }
        alvo.Value!.CorrigirTextos(textos.Value.Descricao, textos.Value.Orientacao);
        dado.Aprovacao.AoEditarItem(protecaoMudou: false);
        return Result.Success();
    }

    internal Result Reordenar(IReadOnlyList<string>? codigosEmOrdem)
    {
        if (RecusaDeEstado() is { } recusa)
        {
            return Result.Failure(recusa);
        }
        Result<string[]> ordem = ConferenciaDosValoresDoDado.ConferirOrdem(codigosEmOrdem, CodigosDosValores);
        if (ordem.IsFailure)
        {
            return Result.ValidationFailure(ordem.Errors);
        }

        AplicarOrdem(ordem.Value!);
        return Result.Success();
    }

    internal Result DefinirAtivo(string codigo, bool ativo)
    {
        Result<DadoValorDominio> alvo = ValorDoDadoDoAdministrador(codigo);
        if (alvo.IsFailure)
        {
            return Result.Failure(alvo.Error!);
        }
        if (alvo.Value!.Ativo == ativo)
        {
            return Result.Failure(ativo ? JaAtivo : JaDesativado);
        }

        alvo.Value.DefinirAtivo(ativo);
        dado.Aprovacao.AoEditarItem(protecaoMudou: false);
        return Result.Success();
    }

    private IReadOnlyCollection<string> CodigosDosValores => [.. valores.Select(static v => v.Codigo)];

    // Valor na posição em que já está não é regravado: sem mudança, o EF não marca a linha e a
    // versão do dado não avança.
    private void AplicarOrdem(string[] codigosEmOrdem)
    {
        foreach ((int posicao, string codigo) in codigosEmOrdem.Index())
        {
            PorCodigo(codigo)!.DefinirOrdem(posicao);
        }

        dado.Aprovacao.AoEditarItem(protecaoMudou: false);
    }

    private Result<DadoValorDominio> ValorDoDadoDoAdministrador(string codigo)
    {
        if (RecusaDeSistema() is { } recusa)
        {
            return Result<DadoValorDominio>.Failure(recusa);
        }

        return ComoResultado(codigo);
    }

    private Result<DadoValorDominio> ValorEditavel(string codigo)
    {
        if (RecusaDeEstado() is { } recusa)
        {
            return Result<DadoValorDominio>.Failure(recusa);
        }

        return ComoResultado(codigo);
    }

    private Result<DadoValorDominio> ComoResultado(string codigo) =>
        PorCodigo(codigo) is { } valor
            ? Result<DadoValorDominio>.Success(valor)
            : Result<DadoValorDominio>.Failure(ValorNaoEncontrado);

    private DomainError? RecusaDeEstado() =>
        ConferenciaDosValoresDoDado.RecusaDeEstado(RecusaDeSistema(), dado.Dominio, dado.DadoDeMembroAgregado, dado.FonteValores);

    private DomainError? RecusaDeSistema() => dado.SemeadoPeloSistema ? RedefinicaoDoDadoDeSistema.RecusaDaDefinicao : null;

    private DadoValorDominio? PorCodigo(string codigo) =>
        valores.FirstOrDefault(v => string.Equals(v.Codigo, codigo, StringComparison.Ordinal));
}
