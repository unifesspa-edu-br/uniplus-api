namespace Unifesspa.UniPlus.OrganizacaoInstitucional.Application.Commands.Unidades;

using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.OrganizacaoInstitucional.Domain.Entities;
using Unifesspa.UniPlus.OrganizacaoInstitucional.Domain.Enums;
using Unifesspa.UniPlus.OrganizacaoInstitucional.Domain.Interfaces;
using Unifesspa.UniPlus.OrganizacaoInstitucional.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Contracts;

/// <summary>Confere os campos, identificadores e a hierarquia antes da gravação.</summary>
public sealed class ConferenciaDoCadastroDaUnidade
{
    private const int LimiteDeProcessos = 5;
    private readonly IUnidadeRepository _unidades;
    private readonly IProcessosQueCitamCadastroReader _processos;
    private readonly IInstituicaoRepository _instituicoes;

    public ConferenciaDoCadastroDaUnidade(
        IUnidadeRepository unidades, IInstituicaoRepository instituicoes, IProcessosQueCitamCadastroReader processos)
    {
        ArgumentNullException.ThrowIfNull(unidades);
        ArgumentNullException.ThrowIfNull(instituicoes);

        ArgumentNullException.ThrowIfNull(processos);
        _processos = processos;
        _unidades = unidades;
        _instituicoes = instituicoes;
    }

    internal async Task<Result<Unidade>> ConferirNovaAsync(CriarUnidadeCommand command, CancellationToken cancellationToken)
    {
        Result validacao = ValidarPayloadDaCriacao(command);
        List<FieldError> recusas = [.. validacao.Errors];
        await ConferirConflitosAsync(command.Identificadores(), null, command.UnidadeSuperiorId, recusas, cancellationToken).ConfigureAwait(false);
        return recusas.Count == 0 ? NovaUnidade(command) : Result<Unidade>.ValidationFailure(recusas);
    }

    internal async Task<Result<Unidade>> ConferirAtualizacaoAsync(
        AtualizarUnidadeCommand command, CancellationToken cancellationToken)
    {
        Unidade? unidade = await _unidades.ObterPorIdAsync(command.Id, cancellationToken).ConfigureAwait(false);
        List<FieldError> recusas = [.. ValidarPayloadDaAtualizacao(command, unidade).Errors];
        Adicionar(recusas, "unidadeSuperiorId", await RecusaDoSuperiorAsync(command.UnidadeSuperiorId, unidade?.Id, cancellationToken).ConfigureAwait(false));
        if (unidade is not null)
            await ConferirIdentificadoresAsync(command.Identificadores(), unidade, recusas, cancellationToken).ConfigureAwait(false);
        if (unidade is null) recusas.Add(new FieldError(null, UnidadeHandlerErros.NaoEncontrada()));
        return recusas.Count == 0 ? Result<Unidade>.Success(unidade!) : Result<Unidade>.ValidationFailure(recusas);
    }

    internal async Task<Result<Unidade>> ConferirRemocaoAsync(Guid unidadeId, CancellationToken cancellationToken)
    {
        Unidade? unidade = await _unidades.ObterPorIdAsync(unidadeId, cancellationToken).ConfigureAwait(false);
        if (unidade is null) return Result<Unidade>.Failure(UnidadeHandlerErros.NaoEncontrada());
        List<FieldError> recusas = await RecusasDaRemocaoAsync(unidade, cancellationToken).ConfigureAwait(false);
        return recusas.Count == 0 ? Result<Unidade>.Success(unidade) : Result<Unidade>.ValidationFailure(recusas);
    }

    private static Result ValidarPayloadDaCriacao(CriarUnidadeCommand command) =>
        Unidade.ValidarCampos(
            command.Nome,
            command.Identificadores(),
            command.Cidade(),
            TipoDaUnidadeDaEntrada.Ler(command.Tipo),
            command.Vigencia(),
            command.UnidadeAcademica);

    private static Result ValidarPayloadDaAtualizacao(AtualizarUnidadeCommand command, Unidade? unidade)
    {
        Result campos = Unidade.ValidarCampos(
            command.Nome,
            command.Identificadores(),
            command.Cidade(),
            TipoDaUnidadeDaEntrada.Ler(command.Tipo),
            new VigenciaDaUnidade(unidade?.VigenciaInicio ?? DateOnly.MinValue, unidade is null ? null : command.VigenciaFim),
            command.UnidadeAcademica);
        Result motivo = UnidadeIdentificadorHistorico.ValidarMotivoMudanca(command.MotivoMudancaIdentificador);

        return campos.IsFailure || motivo.IsFailure
            ? Result.ValidationFailure([.. campos.Errors, .. motivo.Errors])
            : Result.Success();
    }

    private static Result<Unidade> NovaUnidade(CriarUnidadeCommand command) =>
        Unidade.Criar(
            command.Nome,
            command.Identificadores(),
            command.Cidade(),
            command.Vigencia(),
            command.UnidadeSuperiorId,
            CatalogoDe<TipoUnidade>.Obter(command.Tipo!),
            command.UnidadeAcademica);

    private async Task ConferirConflitosAsync(
        IdentificadoresDaUnidade novos, Unidade? atual, Guid? superiorId, List<FieldError> recusas, CancellationToken cancellationToken)
    {
        Adicionar(recusas, "unidadeSuperiorId", await RecusaDoSuperiorAsync(superiorId, atual?.Id, cancellationToken).ConfigureAwait(false));
        await ConferirIdentificadoresAsync(novos, atual, recusas, cancellationToken).ConfigureAwait(false);
    }

    private async Task ConferirIdentificadoresAsync(
        IdentificadoresDaUnidade novos, Unidade? atual, List<FieldError> recusas, CancellationToken cancellationToken)
    {
        if (CampoAceito(recusas, "slug"))
            AdicionarIdentificador(recusas, await RecusaDoSlugAsync(novos, atual, cancellationToken).ConfigureAwait(false));
        if (CampoAceito(recusas, "sigla"))
            AdicionarIdentificador(recusas, await RecusaDaSiglaAsync(novos, atual, cancellationToken).ConfigureAwait(false));
        if (CampoAceito(recusas, "codigo"))
            AdicionarIdentificador(recusas, await RecusaDoCodigoAsync(novos, atual, cancellationToken).ConfigureAwait(false));
    }

    private static void AdicionarIdentificador(List<FieldError> recusas, FieldError? recusa)
    {
        if (recusa is not null) recusas.Add(recusa);
    }

    private static bool CampoAceito(List<FieldError> recusas, string campo) => recusas.All(e => e.Field != campo);

    private static void Adicionar(List<FieldError> recusas, string campo, DomainError? recusa)
    {
        if (recusa is not null) recusas.Add(new FieldError(campo, recusa));
    }

    private async Task<FieldError?> RecusaDoSlugAsync(
        IdentificadoresDaUnidade novos, Unidade? atual, CancellationToken cancellationToken)
    {
        Slug slug = Slug.From(novos.Slug).Value!;
        bool mudou = atual is null || !string.Equals(slug.Valor, atual.Slug.Valor, StringComparison.OrdinalIgnoreCase);

        return mudou && await _unidades.SlugExisteEntreVivosAsync(slug, atual?.Id, cancellationToken).ConfigureAwait(false)
            ? UnidadeHandlerErros.SlugJaExiste()
            : null;
    }

    private async Task<FieldError?> RecusaDaSiglaAsync(
        IdentificadoresDaUnidade novos, Unidade? atual, CancellationToken cancellationToken)
    {
        bool mudou = atual is null || !string.Equals(novos.Sigla, atual.Sigla, StringComparison.OrdinalIgnoreCase);

        return mudou && await _unidades.SiglaExisteEntreVivosAsync(novos.Sigla!, atual?.Id, cancellationToken).ConfigureAwait(false)
            ? UnidadeHandlerErros.SiglaJaExiste()
            : null;
    }

    private async Task<FieldError?> RecusaDoCodigoAsync(
        IdentificadoresDaUnidade novos, Unidade? atual, CancellationToken cancellationToken)
    {
        // Código é case-sensitive (o agregado preserva a caixa e o índice único também):
        // Ordinal faz ABC→abc disparar a conferência em vez de estourar no índice.
        bool mudou = atual is null || !string.Equals(novos.Codigo!.Trim(), atual.Codigo, StringComparison.Ordinal);

        return mudou && await _unidades.CodigoExisteEntreVivosAsync(novos.Codigo!, atual?.Id, cancellationToken).ConfigureAwait(false)
            ? UnidadeHandlerErros.CodigoJaExiste()
            : null;
    }

    private async Task<DomainError?> RecusaDoSuperiorAsync(Guid? superiorId, Guid? unidadeId, CancellationToken cancellationToken)
    {
        if (superiorId is not { } superior)
        {
            return null;
        }

        return superior == unidadeId
            ? UnidadeHandlerErros.SuperiorIgualAUnidade()
            : await RecusaDaHierarquiaAsync(superior, unidadeId, cancellationToken).ConfigureAwait(false);
    }

    private async Task<DomainError?> RecusaDaHierarquiaAsync(Guid superiorId, Guid? unidadeId, CancellationToken cancellationToken)
    {
        if (await _unidades.ObterPorIdAsync(superiorId, cancellationToken).ConfigureAwait(false) is null)
        {
            return UnidadeHandlerErros.SuperiorNaoEncontrado();
        }

        return unidadeId is { } id
            && await _unidades.EhDescendenteAsync(superiorId, id, cancellationToken).ConfigureAwait(false)
            ? UnidadeHandlerErros.SuperiorDescendenteDaUnidade()
            : null;
    }

    private async Task<List<FieldError>> RecusasDaRemocaoAsync(Unidade unidade, CancellationToken cancellationToken)
    {
        List<FieldError> recusas = [];
        if (await _unidades.PossuiSubordinadasVivasAsync(unidade.Id, cancellationToken).ConfigureAwait(false))
            recusas.Add(new FieldError(null, UnidadeHandlerErros.RemocaoBloqueadaPorSubordinadas()));
        if (await _instituicoes.ExisteComUnidadeRaizAsync(unidade.Id, cancellationToken).ConfigureAwait(false))
            recusas.Add(new FieldError(null, UnidadeHandlerErros.RemocaoBloqueadaPorInstituicao()));
        ProcessosQueCitamCadastro processos = await _processos.ListarAsync(
            CadastroCitadoPorProcesso.Unidade, unidade.Id, LimiteDeProcessos, cancellationToken).ConfigureAwait(false);
        if (processos.Total > 0)
            recusas.Add(new FieldError(null, UnidadeHandlerErros.RemocaoBloqueadaPorProcessoSeletivo(unidade.Sigla, processos.Relacao())));
        return recusas;
    }
}
