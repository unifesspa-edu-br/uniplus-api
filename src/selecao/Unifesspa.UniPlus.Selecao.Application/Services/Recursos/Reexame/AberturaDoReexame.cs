namespace Unifesspa.UniPlus.Selecao.Application.Services.Recursos.Reexame;

using Unifesspa.UniPlus.Application.Abstractions.Respostas;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.DTOs.Recursos;
using Unifesspa.UniPlus.Selecao.Application.Queries.Recursos;
using Unifesspa.UniPlus.Selecao.Application.Services.CadastrosDaBanca;
using Unifesspa.UniPlus.Selecao.Contracts;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;

/// <summary>Abre para a banca o que ela tem a reexaminar num recurso, com a identificação da pessoa candidata do cadastro.</summary>
public sealed class AberturaDoReexame(
    LeituraDoReexame leitura, ItensDoReexameAberto itens, ProjecaoDosCadastros projecao, INumerosDasInscricoes numeros)
{
    internal async Task<Result<ReexameAbertoDto>> AbrirAsync(ObterReexameDoRecursoQuery query, CancellationToken cancellationToken)
    {
        Result<ReexameLido> lido = await leitura
            .LerAsync(new(query.ProcessoSeletivoId, query.AtoAutorizado, query.RecursoId), cancellationToken).ConfigureAwait(false);

        return lido.IsSuccess
            ? Result<ReexameAbertoDto>.Success(await MontarAsync(query, lido.Value!, cancellationToken).ConfigureAwait(false))
            : Result<ReexameAbertoDto>.Failure(lido.Error!);
    }

    private async Task<ReexameAbertoDto> MontarAsync(
        ObterReexameDoRecursoQuery query, ReexameLido lido, CancellationToken cancellationToken)
    {
        ReexameAbertoDto aberto = new(query.RecursoId,
            await NumeroAsync(query.ProcessoSeletivoId, lido, cancellationToken).ConfigureAwait(false),
            CodigoComRotulo<SituacaoDoReexame>.De(DocumentoDoReexame.SituacaoDoConjunto(lido.Documentos)))
        {
            ConcluidoEm = DocumentoDoReexame.ConcluidoEm(lido.Documentos, lido.Conclusoes),
            Itens = await itens.MontarAsync(lido, cancellationToken).ConfigureAwait(false),
            RespostasQueDispensaram = lido.Cadastro.RespostasQueDispensaram,
            Motivos = lido.Motivos,
            Impedimentos = ImpedimentosDoReexame.De(lido),
        };

        return await ComQuemEAPessoaAsync(aberto, query.ProcessoSeletivoId, lido, cancellationToken).ConfigureAwait(false);
    }

    private async Task<string> NumeroAsync(Guid processoId, ReexameLido lido, CancellationToken cancellationToken)
    {
        Guid inscricaoId = lido.Reexame.Cadastro.Encaminhamento.InscricaoId;
        IReadOnlyDictionary<Guid, string> daInscricao = await numeros
            .LerAsync(processoId, [inscricaoId], cancellationToken).ConfigureAwait(false);

        return daInscricao[inscricaoId];
    }

    private async Task<ReexameAbertoDto> ComQuemEAPessoaAsync(
        ReexameAbertoDto aberto, Guid processoId, ReexameLido lido, CancellationToken cancellationToken)
    {
        IReadOnlyDictionary<Guid, string> nomes = await projecao
            .LerNomesAsync(processoId, [lido.Reexame.Cadastro], cancellationToken).ConfigureAwait(false);
        IdentificacaoNoCadastro pessoa = lido.Cadastro.Lido.Identificacao;

        return aberto with
        {
            Nome = nomes.GetValueOrDefault(lido.Reexame.Cadastro.Encaminhamento.InscricaoId),
            NomeCivil = pessoa.NomeCivil,
            NomeSocial = pessoa.NomeSocial,
            Cpf = pessoa.Cpf,
        };
    }
}
