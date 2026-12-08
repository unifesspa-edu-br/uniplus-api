namespace Unifesspa.UniPlus.OrganizacaoInstitucional.Application.Commands.Instituicoes;

using Unifesspa.UniPlus.Kernel.Domain.Enderecos;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.OrganizacaoInstitucional.Domain.Entities;
using Unifesspa.UniPlus.OrganizacaoInstitucional.Domain.Enums;
using Unifesspa.UniPlus.OrganizacaoInstitucional.Domain.Errors;
using Unifesspa.UniPlus.OrganizacaoInstitucional.Domain.Interfaces;
using Unifesspa.UniPlus.OrganizacaoInstitucional.Domain.ValueObjects;

/// <summary>Confere os campos e o vínculo da instituição antes da gravação.</summary>
public sealed class ConferenciaDoCadastroDaInstituicao
{
    private readonly IInstituicaoRepository _instituicoes;
    private readonly IUnidadeRepository _unidades;

    public ConferenciaDoCadastroDaInstituicao(IInstituicaoRepository instituicoes, IUnidadeRepository unidades)
    {
        ArgumentNullException.ThrowIfNull(instituicoes);
        ArgumentNullException.ThrowIfNull(unidades);

        _instituicoes = instituicoes;
        _unidades = unidades;
    }

    internal async Task<Result<Instituicao>> ConferirNovaAsync(
        CriarInstituicaoCommand command, DateTimeOffset agora, CancellationToken cancellationToken)
    {
        (Result validacao, ReferenciaEnderecoGeo? endereco) = PrevalidacaoDaInstituicao.Executar(command, agora);
        List<FieldError> recusas = [.. validacao.Errors];
        AdicionarVinculo(recusas, await RecusaDoVinculoAsync(command.UnidadeRaizId, cancellationToken).ConfigureAwait(false));
        if (await _instituicoes.ExisteAlgumaVivaAsync(cancellationToken).ConfigureAwait(false))
            recusas.Add(new FieldError(null, InstituicaoHandlerErros.JaExisteInstituicaoViva()));
        return recusas.Count == 0
            ? Instituicao.Criar(command.Identificacao(), command.Cidade().Carimbada(CidadeDaSede.Nenhuma, agora), endereco, command.UnidadeRaizId)
            : Result<Instituicao>.ValidationFailure(recusas);
    }

    internal async Task<Result<Instituicao>> ConferirAtualizacaoAsync(
        AtualizarInstituicaoCommand command, DateTimeOffset agora, CancellationToken cancellationToken)
    {
        (Result validacao, _) = PrevalidacaoDaInstituicao.Executar(command, agora);
        List<FieldError> recusas = [.. validacao.Errors];
        AdicionarVinculo(recusas, await RecusaDoVinculoAsync(command.UnidadeRaizId, cancellationToken).ConfigureAwait(false));
        Instituicao? instituicao = await _instituicoes.ObterPorIdAsync(command.Id, cancellationToken).ConfigureAwait(false);
        if (instituicao is null) recusas.Add(new FieldError(null, InstituicaoHandlerErros.NaoEncontrada()));
        return recusas.Count == 0 ? Result<Instituicao>.Success(instituicao!) : Result<Instituicao>.ValidationFailure(recusas);
    }

    private static void AdicionarVinculo(List<FieldError> recusas, DomainError? recusa)
    {
        if (recusa is not null) recusas.Add(new FieldError("unidadeRaizId", recusa));
    }

    /// <summary>
    /// A recusa do vínculo já lido: <see langword="null"/> quando a Unidade é uma reitoria viva.
    /// </summary>
    internal static DomainError? RecusaDoVinculo(Unidade? unidade)
    {
        if (unidade is null)
        {
            return new DomainError(
                InstituicaoErrorCodes.UnidadeRaizNaoEncontrada,
                "A Unidade informada como raiz não foi encontrada ou foi removida.");
        }

        return unidade.Tipo == TipoUnidade.Reitoria
            ? null
            : new DomainError(
                InstituicaoErrorCodes.UnidadeRaizNaoEhReitoria,
                "A Unidade informada como raiz da Instituição deve ser do tipo reitoria.");
    }

    private async Task<DomainError?> RecusaDoVinculoAsync(Guid? unidadeRaizId, CancellationToken cancellationToken)
    {
        if (unidadeRaizId is not { } id)
        {
            return null;
        }

        Unidade? unidade = await _unidades.ObterPorIdParaLeituraAsync(id, cancellationToken).ConfigureAwait(false);
        return RecusaDoVinculo(unidade);
    }
}
