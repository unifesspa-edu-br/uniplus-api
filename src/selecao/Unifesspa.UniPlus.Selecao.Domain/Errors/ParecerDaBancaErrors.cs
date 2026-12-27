namespace Unifesspa.UniPlus.Selecao.Domain.Errors;

using System.Globalization;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas.AnaliseDosDocumentos;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>As recusas do conteúdo do parecer, com o texto que a pessoa lê. Nenhuma repete o valor recusado.</summary>
public static class ParecerDaBancaErrors
{
    private static readonly CultureInfo Portugues = CultureInfo.GetCultureInfo("pt-BR");

    private static string Numero(int limite) => limite.ToString("N0", Portugues);

    public static DomainError DocumentoNaoInformado() => new(CodigosDeValidacao.Obrigatorio, "Informe de qual documento é a decisão.");

    public static DomainError ResultadoNaoInformado() => new(CodigosDeValidacao.Obrigatorio, "Informe o resultado do documento.");

    public static DomainError MotivoNaoInformado() => new(CodigosDeValidacao.Obrigatorio, "Informe o motivo de o documento não ter sido aceito.");

    public static DomainError TextoNaoInformado() => new(CodigosDeValidacao.Obrigatorio, "Informe o texto que explica por que o documento não foi aceito.");

    public static DomainError DataDeEmissaoNaoInformada() => new(CodigosDeValidacao.Obrigatorio, "Informe a data de emissão do documento.");

    public static DomainError DataDeVencimentoNaoInformada() => new(CodigosDeValidacao.Obrigatorio, "Informe a data de vencimento do documento.");

    public static DomainError MotivoFavoravelNaoInformado() => new(CodigosDeValidacao.Obrigatorio, "Informe o motivo do aceite.");

    public static DomainError TextoDoAceiteNaoInformado() => new(CodigosDeValidacao.Obrigatorio, "Informe a justificativa do aceite.");

    public static DomainError FundamentacaoNaoInformada() => new(CodigosDeValidacao.Obrigatorio, "Informe a fundamentação da decisão.");

    public static DomainError MotivoDaDecisaoNaoInformado() => new(CodigosDeValidacao.Obrigatorio, "Informe o motivo da decisão.");

    public static DomainError TextoAcimaDoLimite() => new(CodigosDeValidacao.Tamanho, $"O texto deve ter no máximo {Numero(TextoDoParecer.ComprimentoMaximo)} caracteres.");

    public static DomainError CaractereNaoAceito() =>
        new(CodigosDeValidacao.Formato, "O texto tem um caractere invisível que não é aceito. Apague o trecho e digite de novo.");

    public static DomainError ItemDesconhecido() => new(ParecerDaBancaErrorCodes.ItemDesconhecido, "Este documento não está entre os que devem ser decididos.");

    public static DomainError ItemRepetido() => new(ParecerDaBancaErrorCodes.ItemRepetido, "Informe uma só decisão para cada documento.");

    public static DomainError ResultadoInvalido() => new(ParecerDaBancaErrorCodes.ResultadoInvalido, "Informe ACEITO ou NAO_ACEITO.");

    public static DomainError MotivoInvalido() => new(ParecerDaBancaErrorCodes.MotivoInvalido, "Escolha um dos motivos configurados para esta banca.");

    public static DomainError ItemAceitoComFundamentacao() =>
        new(ParecerDaBancaErrorCodes.ItemAceitoComFundamentacao, "Retire o motivo, o texto e os itens do edital, ou mude o resultado.");

    public static DomainError AceiteSemDocumento() => new(ParecerDaBancaErrorCodes.AceiteSemDocumento,
        "O documento é obrigatório e não foi enviado. Mude o resultado para não aceito e informe o motivo e o texto.");

    public static DomainError ItemDoEditalNaoInformado(int posicao) =>
        new(CodigosDeValidacao.Obrigatorio, $"Informe o item do edital na posição {Numero(posicao)} ou retire a linha vazia.");

    public static DomainError ItemDoEditalAcimaDoLimite(int posicao) => new(CodigosDeValidacao.Tamanho,
        $"O item do edital na posição {Numero(posicao)} deve ter no máximo {Numero(ItensDoEditalDescumpridos.TamanhoMaximoDoItem)} caracteres.");

    public static DomainError ItemDoEditalComCaractereNaoAceito(int posicao) => new(CodigosDeValidacao.Formato,
        $"O item do edital na posição {Numero(posicao)} tem quebra de linha, tabulação ou caractere que não é aceito. Apague o trecho e digite de novo.");

    public static DomainError ItemDoEditalRepetido(int posicao) => new(ParecerDaBancaErrorCodes.ItemDoEditalRepetido,
        $"O item do edital na posição {Numero(posicao)} já foi informado antes. Informe cada item uma só vez.");

    public static DomainError ItensDoEditalNaoAdmitidos() => new(ParecerDaBancaErrorCodes.ItensDoEditalNaoAdmitidos,
        "Retire os itens do edital: eles não são admitidos no resultado favorável.");

    public static DomainError DataNaoExigida() => new(ParecerDaBancaErrorCodes.DataNaoExigida, "O edital não pede esta data para o documento. Retire a data.");

    public static DomainError ItemSemDecisao() => new(ParecerDaBancaErrorCodes.ItemSemDecisao, "Decida todos os documentos antes de registrar.");

    public static DomainError ItemSemAcesso() =>
        new(ParecerDaBancaErrorCodes.ItemSemAcesso, "Quem não pode abrir o documento não pode decidir sobre ele.");

    public static DomainError AceiteComExigenciaNaoAtendida() =>
        new(ParecerDaBancaErrorCodes.AceiteComExigenciaNaoAtendida, "Há exigência não atendida. Retire o motivo e o texto do aceite.");

    public static DomainError Repetido() => new(ParecerDaBancaErrorCodes.Repetido, "Mude alguma decisão ou algum texto para registrar de novo.");
}
