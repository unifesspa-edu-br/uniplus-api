namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.Entities;

using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Assinantes;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.DocumentosDoResultado;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>Um pedido de documento do resultado e os arquivos que o sistema geraria para ele.</summary>
internal static class ApoioDoDocumentoDoResultado
{
    internal static readonly Guid Processo = Guid.CreateVersion7();
    internal static readonly Guid Calculo = Guid.CreateVersion7();
    internal static readonly Guid Versao = Guid.CreateVersion7();
    internal static readonly string Resumo = new('c', 64);
    internal static readonly DateTimeOffset PedidoEm = new(2027, 1, 22, 14, 30, 0, TimeSpan.Zero);
    internal static readonly DateTimeOffset PrazoAte = PedidoEm.AddMinutes(10);
    internal static readonly DateTimeOffset GeradoEm = PedidoEm.AddMinutes(2);

    /// <summary>A lista da fase, em que só a primeira e a terceira pessoas podem assinar.</summary>
    internal static AssinantesDaEmissao Assinantes { get; } = AssinantesDaEmissao.Criar(
    [
        new AssinanteApto(1, "conta-ficticia-a", "Betina Fictícia"), new AssinantePulado(2, CausaDoAssinantePulado.SemAutoridade),
        new AssinanteApto(3, "conta-ficticia-c", "Breno Fictício"),
    ]);

    internal static DocumentoDoResultado Pedido() => DocumentoDoResultado.Pedir(
        OcorrenciaDoItemDoEdital.Criar(Processo, "resultado-preliminar", 2), new CalculoDeOrigem(Calculo), Versao, Resumo,
        new("conta-do-ceps", "Servidora de Teste", PedidoEm), PrazoAte, Assinantes);

    /// <summary>O documento já na situação indicada, que é final para todas menos a de geração.</summary>
    internal static DocumentoDoResultado Na(SituacaoDoDocumentoDoResultado situacao)
    {
        DocumentoDoResultado documento = Pedido();
        _ = situacao switch
        {
            SituacaoDoDocumentoDoResultado.Pronto => documento.Concluir(Completos(), GeradoEm),
            SituacaoDoDocumentoDoResultado.Falhou => documento.Falhar(FalhaNaGeracaoDoDocumento.ServicoIndisponivel),
            SituacaoDoDocumentoDoResultado.Descartado => documento.Descartar(),
            SituacaoDoDocumentoDoResultado.Substituido => documento.Concluir(Completos(), GeradoEm)
                && documento.EncerrarPorNovaEmissao(GeradoEm),
            _ => true,
        };
        return documento;
    }

    internal static ArquivoGerado Arquivo(
        AnexoDoResultado anexo = AnexoDoResultado.Classificacao, int parte = 1, int total = 1, DocumentoAPublicar? documento = null, params Guid[] inscricoes) =>
        new(anexo, parte, total, documento ?? Gravado(), inscricoes);

    internal static ArquivoGerado Planilha(
        AnexoDoResultado anexo = AnexoDoResultado.Classificacao, DocumentoAPublicar? documento = null, params Guid[] inscricoes) =>
        new(anexo, 1, 1, documento ?? Gravado(formato: FormatoDeDocumento.Ods), inscricoes);

    /// <summary>Os arquivos de um documento da classificação com uma parte por anexo: o PDF e a planilha de cada um.</summary>
    internal static ArquivoGerado[] Completos() =>
        [Arquivo(), Arquivo(AnexoDoResultado.ListaDeEspera), Planilha(), Planilha(AnexoDoResultado.ListaDeEspera)];

    /// <summary>O registro de um arquivo que o sistema já gravou.</summary>
    internal static DocumentoAPublicar Gravado(Guid? processo = null, FormatoDeDocumento formato = FormatoDeDocumento.Pdf)
    {
        DocumentoAPublicar documento = DocumentoAPublicar.IniciarGerado(processo ?? Processo, "Resultado preliminar – Anexo I", formato, PrazoAte);
        documento.RegistrarGerado(2048, new string('d', 64), GeradoEm);
        return documento;
    }
}
