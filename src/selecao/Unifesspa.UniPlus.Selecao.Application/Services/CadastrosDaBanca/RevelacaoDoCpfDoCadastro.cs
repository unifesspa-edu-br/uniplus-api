namespace Unifesspa.UniPlus.Selecao.Application.Services.CadastrosDaBanca;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.DTOs;
using Unifesspa.UniPlus.Selecao.Application.Queries.CadastrosDaBanca;
using Unifesspa.UniPlus.Selecao.Application.Services.InscricaoAdministrativa;
using Unifesspa.UniPlus.Selecao.Domain.Services;

/// <summary>
/// Revela à banca o CPF completo da pessoa candidata de um cadastro, e só dela. A ordem: o acesso ao cadastro, o mesmo da consulta; a
/// permissão de revelar, com o registro da decisão; e só então a leitura da resposta. A falha do registro interrompe a operação.
/// </summary>
public sealed class RevelacaoDoCpfDoCadastro(
    AcessoAoCadastro cadastros, LeituraDosCadastros leitura, ILeitorDasRespostasDasInscricoes respostas)
{
    private static readonly RespostasPedidas SoOCpf = new(
        new HashSet<string>([ConjuntoBasicoDaInscricao.Cpf], StringComparer.Ordinal), new Dictionary<string, IReadOnlySet<string>>());

    /// <returns>O CPF, ou a recusa do campo inexistente quando a pessoa não pode revelar ou o CPF não foi informado.</returns>
    internal async Task<Result<CampoReveladoDto>> RevelarAsync(
        RevelarCpfDoCadastroQuery query, LeitorDosCadastros leitor, CancellationToken cancellationToken)
    {
        Result<CadastroPermitido> permitido = await cadastros
            .ExigirAsync(query.AtoAutorizado, query.AvaliacaoId, leitor, cancellationToken).ConfigureAwait(false);
        if (permitido.IsFailure) return Result<CampoReveladoDto>.Failure(permitido.Error!);

        CadastroNaVersao cadastro = permitido.Value!.NaVersao;
        DomainError? recusa = await cadastros
            .RecusaDeRevelarOCpfAsync(query.AtoAutorizado, cadastro.Encaminhamento, cancellationToken).ConfigureAwait(false);
        if (recusa is not null) return Result<CampoReveladoDto>.Failure(recusa);

        return await LerAsync(query.AvaliacaoId, cadastro, cancellationToken).ConfigureAwait(false) is { } cpf
            ? Result<CampoReveladoDto>.Success(new(ConjuntoBasicoDaInscricao.Cpf, cpf))
            : Result<CampoReveladoDto>.Failure(ErrosDoCampoDaInscricao.NaoEncontrado);
    }

    // Dos mesmos envios que o cadastro mostra.
    private async Task<string?> LerAsync(Guid avaliacaoId, CadastroNaVersao cadastro, CancellationToken cancellationToken)
    {
        CadastroALer pedido = new(avaliacaoId, cadastro, ExigenciasDaBanca.Nenhuma);
        CadastroLido lido = (await leitura.LerSemDocumentosAsync([pedido], cancellationToken).ConfigureAwait(false))[0];
        IReadOnlyDictionary<Guid, RespostasLidas> lidas = await respostas.LerDosEnviosAsync(
            [new(avaliacaoId, lido.Inscricao.Id, lido.Envios.ComAsRespostas)], SoOCpf, cancellationToken).ConfigureAwait(false);
        return IdentificacaoNoCadastro.CpfDaPessoaCandidata(lidas[avaliacaoId].Formulario.Preenchimento.Respostas);
    }
}
