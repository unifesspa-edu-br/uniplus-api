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

/// <summary>Consulta a oferta com os cadastros e a hierarquia atuais.</summary>
public static class AssinantesElegiveisDoRascunhoQueryHandler
{
    public static async Task<Result<IReadOnlyList<AssinanteElegivelDto>>> Handle(
        AssinantesElegiveisDoRascunhoQuery query, IRascunhoDeProcessoSeletivoRepository rascunhos,
        IVerificadorDeAcesso verificador, IUnidadeReader unidades, IAssinanteReader assinantes,
        LeituraDosAssinantesDaConfiguracao leitura, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(query);
        ArgumentNullException.ThrowIfNull(rascunhos);
        ArgumentNullException.ThrowIfNull(verificador);
        ArgumentNullException.ThrowIfNull(unidades);
        ArgumentNullException.ThrowIfNull(assinantes);
        ArgumentNullException.ThrowIfNull(leitura);
        Result<RascunhoDeProcessoSeletivo> rascunho = await LeituraDoRascunhoAcessivel.LerAsync(query.Id, rascunhos, verificador, cancellationToken).ConfigureAwait(false);
        if (rascunho.IsFailure) return Result<IReadOnlyList<AssinanteElegivelDto>>.Failure(rascunho.Error!);
        Result<UnidadeView> unidade = await ResolverUnidadeAsync(rascunho.Value!.Documento, query.Chave, unidades, cancellationToken).ConfigureAwait(false);
        return unidade.IsFailure ? Result<IReadOnlyList<AssinanteElegivelDto>>.Failure(unidade.Error!)
            : await ConsultarAsync(unidade.Value!.Id, unidades, assinantes, leitura, cancellationToken).ConfigureAwait(false);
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

    private static async Task<Result<IReadOnlyList<AssinanteElegivelDto>>> ConsultarAsync(
        Guid unidadeId, IUnidadeReader unidades, IAssinanteReader assinantes, LeituraDosAssinantesDaConfiguracao leitura, CancellationToken cancellationToken)
    {
        EstruturaDasUnidadesAtivas estrutura = await leitura.LerEstruturaAsync([unidadeId], cancellationToken).ConfigureAwait(false);
        if (AutoridadeParaAssinar.Avaliar(unidadeId, unidadeId, estrutura) == ResultadoDaAutoridade.HierarquiaComCiclo)
            return Result<IReadOnlyList<AssinanteElegivelDto>>.Failure(new DomainError(AssinantesErrorCodes.HierarquiaComCiclo, "A hierarquia das unidades forma um ciclo; a autoridade para assinar não pode ser conferida."));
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
