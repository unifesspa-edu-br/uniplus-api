namespace Unifesspa.UniPlus.Selecao.Application.Services.Recursos;

public sealed class FalhaTecnicaNaAplicacaoDaNotaException(Exception excecao)
    : Exception("Falha técnica ao aplicar a decisão de recurso às notas.", excecao);
