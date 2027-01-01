namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas.AnaliseDosDocumentos;

using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Entities;

/// <summary>Os documentos de um cadastro que cabe à banca decidir, na ordem das regras de comprovação da versão que a chamada segue.</summary>
public sealed record ItensDaAnalise
{
    private ItensDaAnalise(Guid etapaDaBancaId, ComprovacaoDoCadastro comprovacao, IReadOnlyList<ItemDaAnalise> aDecidir)
    {
        EtapaDaBancaId = etapaDaBancaId;
        Comprovacao = comprovacao;
        ADecidir = aDecidir;
    }

    public IReadOnlyList<ItemDaAnalise> ADecidir { get; }

    internal Guid EtapaDaBancaId { get; }

    internal ComprovacaoDoCadastro Comprovacao { get; }

    /// <summary>
    /// Os itens da etapa da banca. A exigência sem etapa, a de outra etapa e a que não precisa de decisão ficam fora: não têm item nem
    /// identificador.
    /// </summary>
    /// <param name="etapaDaBancaId">A etapa em que a banca atua.</param>
    /// <param name="avaliacaoId">A avaliação do cadastro.</param>
    /// <param name="exigencias">As exigências do cadastro, na ordem das regras.</param>
    /// <param name="comprovacao">As regras de que saem as mesmas exigências, diante do que foi enviado.</param>
    /// <exception cref="ArgumentException">
    /// Uma exigência a decidir não está nas regras: a recusa dela não mudaria o resultado, e o cadastro seria deferido por engano.
    /// </exception>
    public static ItensDaAnalise DaEtapa(
        Guid etapaDaBancaId, Guid avaliacaoId, IReadOnlyList<ExigenciaDoCadastro> exigencias, ComprovacaoDoCadastro comprovacao)
    {
        ArgumentNullException.ThrowIfNull(exigencias);
        ArgumentNullException.ThrowIfNull(comprovacao);
        ExigenciaDoCadastro[] aDecidir = [.. exigencias.Where(
            exigencia => exigencia.EtapaId == etapaDaBancaId && PrecisaDeDecisao(exigencia, comprovacao))];
        return new(etapaDaBancaId, comprovacao, [.. aDecidir.Select(exigencia => ItemDe(avaliacaoId, exigencia, comprovacao))]);
    }

    /// <summary>
    /// Precisa de decisão o documento apresentado, mesmo dispensado. Sem arquivo, precisa o que não foi dispensado e é obrigatório ou muda o
    /// resultado: sem item, a pessoa seria indeferida sem documento nem motivo registrados.
    /// </summary>
    private static bool PrecisaDeDecisao(ExigenciaDoCadastro exigencia, ComprovacaoDoCadastro comprovacao)
    {
        if (exigencia.TemArquivo)
        {
            return true;
        }

        return !exigencia.Dispensada && !comprovacao.AguardaOutraFase(exigencia.ExigenciaId, exigencia.OcorrenciaId)
            && (exigencia.Obrigatoria || comprovacao.FaltaNoEnvio(exigencia.ExigenciaId, exigencia.OcorrenciaId));
    }

    private static ItemDaAnalise ItemDe(Guid avaliacaoId, ExigenciaDoCadastro exigencia, ComprovacaoDoCadastro comprovacao)
    {
        DocumentoExigido documento = comprovacao.DocumentoDa(exigencia.ExigenciaId)
            ?? throw new ArgumentException("As regras de comprovação não são as das exigências do cadastro.", nameof(comprovacao));
        return new(
            ItemDaAnalise.IdentificadorDe(avaliacaoId, exigencia.ExigenciaId, exigencia.OcorrenciaId),
            exigencia.ExigenciaId, exigencia.OcorrenciaId, exigencia.TemArquivo,
            PedeDataDeEmissao: documento.PrazoDeEmissao?.Escolha is EscolhaDoPrazoDeEmissao.ComPrazo,
            PedeDataDeVencimento: documento.Validade?.Escolha is EscolhaDaValidade.ExigeDocumentoValido);
    }
}
