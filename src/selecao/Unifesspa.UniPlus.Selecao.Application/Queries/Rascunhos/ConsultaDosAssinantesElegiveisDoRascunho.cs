namespace Unifesspa.UniPlus.Selecao.Application.Queries.Rascunhos;

using System.Text.Json.Nodes;

using Unifesspa.UniPlus.Authorization.Abstractions;
using Unifesspa.UniPlus.Configuracao.Contracts;
using Unifesspa.UniPlus.Governance.Contracts;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Services;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Assinantes;

/// <summary>
/// Consulta quem pode assinar por uma fase do rascunho: confere o rascunho e a fase, lê a hierarquia das unidades e
/// confere o ciclo, registra quem consultou e só então lê as pessoas. A recusa não registra leitura nem lê o
/// cadastro; sem registro gravado, nenhum nome sai. Nada das pessoas da lista é gravado.
/// </summary>
public sealed class ConsultaDosAssinantesElegiveisDoRascunho(
    IRascunhoDeProcessoSeletivoRepository rascunhos, IVerificadorDeAcesso verificador, IUnidadeReader unidades,
    IAssinanteReader assinantes, LeituraDosAssinantesDaConfiguracao leitura, RegistroDaLeituraDosAssinantes registro)
{
    public async Task<Result<IReadOnlyList<AssinanteElegivelDto>>> ConsultarAsync(
        AssinantesElegiveisDoRascunhoQuery query, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(query);
        Result<RascunhoDeProcessoSeletivo> rascunho = await LeituraDoRascunhoAcessivel.LerAsync(query.Id, rascunhos, verificador, cancellationToken).ConfigureAwait(false);
        if (rascunho.IsFailure) return Result<IReadOnlyList<AssinanteElegivelDto>>.Failure(rascunho.Error!);
        Result<UnidadeView> unidade = await ResolverUnidadeAsync(rascunho.Value!.Documento, query.Chave, unidades, cancellationToken).ConfigureAwait(false);
        if (unidade.IsFailure) return Result<IReadOnlyList<AssinanteElegivelDto>>.Failure(unidade.Error!);
        Result<EstruturaDasUnidadesAtivas> estrutura = await LerHierarquiaAsync(unidade.Value!.Id, leitura, cancellationToken).ConfigureAwait(false);
        if (estrutura.IsFailure) return Result<IReadOnlyList<AssinanteElegivelDto>>.Failure(estrutura.Error!);
        Result registrado = await registro.RegistrarAsync(rascunho.Value!.UnidadeAdministradoraOrigemId, rascunho.Value.Id, cancellationToken).ConfigureAwait(false);
        if (registrado.IsFailure) return Result<IReadOnlyList<AssinanteElegivelDto>>.Failure(registrado.Error!);
        return await LerPessoasAsync(unidade.Value!.Id, estrutura.Value!, assinantes, unidades, cancellationToken).ConfigureAwait(false);
    }

    private static async Task<Result<UnidadeView>> ResolverUnidadeAsync(string documento, string chave, IUnidadeReader unidades, CancellationToken cancellationToken)
    {
        Result<string> codigo = CodigoDaUnidade(documento, chave);
        if (codigo.IsFailure) return Result<UnidadeView>.Failure(codigo.Error!);
        UnidadeView? unidade = await unidades.ObterPorCodigoAsync(codigo.Value!, cancellationToken).ConfigureAwait(false);
        return unidade is null
            ? Result<UnidadeView>.Failure(new DomainError(FaseCronogramaErrorCodes.UnidadeResponsavelNaoEncontrada,
                "A unidade responsável citada pela fase não existe no cadastro de unidades ou foi removida."))
            : Result<UnidadeView>.Success(unidade);
    }

    private static Result<string> CodigoDaUnidade(string documento, string chave)
    {
        JsonArray? fases = JsonNode.Parse(documento)?["cronograma"]?["fases"]?.AsArray();
        JsonNode? fase = fases?.FirstOrDefault(f => string.Equals((string?)f?["chave"], chave, StringComparison.Ordinal));
        if (fase is null) return Result<string>.Failure(new DomainError(MotivoDeDecisaoErrorCodes.FaseOuEtapaNaoEncontrada, "A fase informada não existe neste processo."));
        string? codigo = (string?)fase["unidadeResponsavelCodigo"];
        return codigo is null
            ? Result<string>.Failure(new DomainError("ProcessoSeletivo.FaseSemUnidadeResponsavel", "A fase não possui unidade responsável."))
            : Result<string>.Success(codigo);
    }

    private static async Task<Result<EstruturaDasUnidadesAtivas>> LerHierarquiaAsync(
        Guid unidadeId, LeituraDosAssinantesDaConfiguracao leitura, CancellationToken cancellationToken)
    {
        EstruturaDasUnidadesAtivas estrutura = await leitura.LerEstruturaAsync([unidadeId], cancellationToken).ConfigureAwait(false);
        return AutoridadeParaAssinar.ErroDoCiclo(unidadeId, estrutura) is { } ciclo
            ? Result<EstruturaDasUnidadesAtivas>.Failure(ciclo)
            : Result<EstruturaDasUnidadesAtivas>.Success(estrutura);
    }

    private static async Task<Result<IReadOnlyList<AssinanteElegivelDto>>> LerPessoasAsync(
        Guid unidadeId, EstruturaDasUnidadesAtivas estrutura, IAssinanteReader assinantes, IUnidadeReader unidades, CancellationToken cancellationToken)
    {
        IReadOnlyList<AssinanteView> pessoas = await assinantes.ListarAptosDasUnidadesAsync(estrutura.Unidades, cancellationToken).ConfigureAwait(false);
        List<AssinanteElegivelDto> resultado = [];
        foreach (AssinanteView pessoa in pessoas.Where(p => AutoridadeParaAssinar.Avaliar(p.UnidadeId, unidadeId, estrutura) == ResultadoDaAutoridade.Autorizada))
        {
            UnidadeView? unidade = await unidades.ObterPorIdSemCacheAsync(pessoa.UnidadeId, cancellationToken).ConfigureAwait(false);
            if (unidade is not null) resultado.Add(new(pessoa.Codigo, pessoa.Nome, new(unidade.Nome, unidade.Sigla)));
        }

        return Result<IReadOnlyList<AssinanteElegivelDto>>.Success(resultado);
    }
}
