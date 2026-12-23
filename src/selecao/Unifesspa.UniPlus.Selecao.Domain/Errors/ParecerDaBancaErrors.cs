namespace Unifesspa.UniPlus.Selecao.Domain.Errors;

using Unifesspa.UniPlus.Kernel.Results;

/// <summary>As recusas do conteúdo do parecer, com o texto que a pessoa lê. Nenhuma repete o valor recusado.</summary>
public static class ParecerDaBancaErrors
{
    public static DomainError DocumentoNaoInformado() => new(CodigosDeValidacao.Obrigatorio, "Informe de qual documento é a decisão.");

    public static DomainError ResultadoNaoInformado() => new(CodigosDeValidacao.Obrigatorio, "Informe o resultado do documento.");

    public static DomainError MotivoNaoInformado() => new(CodigosDeValidacao.Obrigatorio, "Informe o motivo de o documento não ter sido aceito.");

    public static DomainError TextoNaoInformado() => new(CodigosDeValidacao.Obrigatorio, "Informe o texto que explica por que o documento não foi aceito.");

    public static DomainError ItemDoEditalNaoInformado() => new(CodigosDeValidacao.Obrigatorio, "Informe o item do edital ou retire a linha vazia.");

    public static DomainError MotivoFavoravelNaoInformado() => new(CodigosDeValidacao.Obrigatorio, "Informe o motivo do aceite.");

    public static DomainError TextoDoAceiteNaoInformado() => new(CodigosDeValidacao.Obrigatorio, "Informe a justificativa do aceite.");

    public static DomainError TextoAcimaDoLimite() => new(CodigosDeValidacao.Tamanho, "O texto deve ter no máximo 2.000 caracteres.");

    public static DomainError ItemDoEditalAcimaDoLimite() => new(CodigosDeValidacao.Tamanho, "O item do edital deve ter no máximo 20 caracteres.");

    public static DomainError ItensDoEditalAcimaDoLimite() => new(CodigosDeValidacao.Tamanho, "Informe no máximo 20 itens do edital por documento.");

    public static DomainError CaractereNaoAceito() =>
        new(CodigosDeValidacao.Formato, "O texto tem um caractere invisível que não é aceito. Apague o trecho e digite de novo.");

    public static DomainError ItemDesconhecido() => new(ParecerDaBancaErrorCodes.ItemDesconhecido, "Este documento não faz parte do cadastro.");

    public static DomainError ItemRepetido() => new(ParecerDaBancaErrorCodes.ItemRepetido, "Informe uma só decisão para cada documento.");

    public static DomainError ResultadoInvalido() => new(ParecerDaBancaErrorCodes.ResultadoInvalido, "Informe ACEITO ou NAO_ACEITO.");

    public static DomainError MotivoInvalido() => new(ParecerDaBancaErrorCodes.MotivoInvalido, "Escolha um dos motivos configurados para esta banca.");

    public static DomainError ItemAceitoComFundamentacao() =>
        new(ParecerDaBancaErrorCodes.ItemAceitoComFundamentacao, "Retire o motivo, o texto e os itens do edital, ou mude o resultado.");

    public static DomainError ItemDoEditalRepetido() => new(ParecerDaBancaErrorCodes.ItemDoEditalRepetido, "Informe cada item do edital uma só vez.");

    public static DomainError ItemSemDecisao() => new(ParecerDaBancaErrorCodes.ItemSemDecisao, "Decida todos os documentos antes de registrar o parecer.");

    public static DomainError ItemSemAcesso() =>
        new(ParecerDaBancaErrorCodes.ItemSemAcesso, "Quem não pode abrir o documento não pode decidir sobre ele.");

    public static DomainError AceiteComItemNaoAceito() =>
        new(ParecerDaBancaErrorCodes.AceiteComItemNaoAceito, "Há documento não aceito. Retire o motivo e o texto do aceite.");
}
