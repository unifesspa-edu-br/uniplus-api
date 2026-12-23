namespace Unifesspa.UniPlus.Selecao.Application.Services.CadastrosDaBanca;

using Unifesspa.UniPlus.Authorization.Abstractions;
using Unifesspa.UniPlus.Authorization.Contracts;
using Unifesspa.UniPlus.Authorization.Projecao;
using Unifesspa.UniPlus.Kernel.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Application.DTOs.Administrativos;
using Unifesspa.UniPlus.Selecao.Application.Permissoes;
using Unifesspa.UniPlus.Selecao.Domain.Entities;

/// <summary>
/// Decide que dados e arquivos dos cadastros a banca pode ver. A permissão que abriu os cadastros a quem os avalia ou conduz a banca vale
/// para toda classe que a análise usa. O acesso é registrado antes de ler qualquer resposta ou documento.
/// </summary>
public sealed class AcessoAoConteudoDoCadastro(IVerificadorDeAcesso verificador, IDecisoesDaRequisicao requisicao)
{
    /// <summary>
    /// Decide as classes pedidas e registra um acesso por inscrição, ainda que nenhuma classe tenha sido pedida. A falha do registro
    /// interrompe a operação. Quem chama já conferiu que a pessoa pode abrir os cadastros.
    /// </summary>
    internal async Task<IPermissoesDaProjecao> DecidirAsync(LeitorDosCadastros leitor, IReadOnlyCollection<Guid> inscricaoIds,
        IEnumerable<(NaturezaDoItem Natureza, ClassificacaoDeProtecao Classe)> pedidas, CancellationToken cancellationToken)
    {
        DecisoesDaProjecao decisoes = Decisoes(leitor, pedidas);
        if (inscricaoIds.Count == 0)
        {
            return decisoes;
        }

        requisicao.Guardar(decisoes);
        await verificador.RegistrarParaCadaAsync(leitor.Decisao, ResourceTiposSelecao.AvaliacaoDaInscricao, [.. inscricaoIds.Distinct()],
            resourceEhInscricao: true, cancellationToken).ConfigureAwait(false);
        return decisoes;
    }

    /// <summary>
    /// Registra que a pessoa abriu um arquivo do cadastro. A falha do registro interrompe a operação. Quem chama já conferiu que ela pode
    /// abrir o cadastro e o arquivo.
    /// </summary>
    internal Task RegistrarAberturaDoArquivoAsync(LeitorDosCadastros leitor, Guid arquivoId, CancellationToken cancellationToken) =>
        verificador.RegistrarParaCadaAsync(leitor.Decisao, ResourceTiposSelecao.DocumentoDaInscricao, [arquivoId],
            resourceEhInscricao: false, cancellationToken);

    /// <summary>Se o arquivo pode ser aberto por causa de ao menos uma das exigências que o usam. Só depende da configuração, e nada registra.</summary>
    internal static bool PermiteOArquivoDeAlguma(LeitorDosCadastros leitor, IReadOnlyCollection<DocumentoExigido> exigencias)
    {
        DecisoesDaProjecao decisoes = Decisoes(leitor, exigencias.Select(static exigencia => (NaturezaDoItem.Arquivo, exigencia.ClassificacaoProtecao)));
        return exigencias.Any(exigencia => PermiteOArquivo(decisoes, exigencia));
    }

    private static DecisoesDaProjecao Decisoes(
        LeitorDosCadastros leitor, IEnumerable<(NaturezaDoItem Natureza, ClassificacaoDeProtecao Classe)> pedidas) => new(pedidas
            .Select(static par => (par.Natureza, ClassificacoesDeProtecao.Resolvida(par.Classe))).Distinct()
            .ToDictionary(static par => par, _ => leitor.Decisao));

    /// <summary>Se o arquivo da exigência pode ser aberto: a classe foi permitida e o documento sensível tem base legal na versão.</summary>
    internal static bool PermiteOArquivo(IPermissoesDaProjecao permissoes, DocumentoExigido exigencia) =>
        permissoes.ItemSai(new ProtecaoDoArquivo(exigencia.ClassificacaoProtecao, exigencia.HipoteseLegal));
}
