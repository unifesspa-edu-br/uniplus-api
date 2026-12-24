namespace Unifesspa.UniPlus.Selecao.Domain.Errors;

/// <summary>Códigos de erro do envio ao INEP e da importação das notas do ENEM.</summary>
public static class NotasDoEnemErrorCodes
{
    public const string EtapaNaoEncontrada = "NotasDoEnem.EtapaNaoEncontrada";
    public const string EtapaSemNotaDoEnem = "NotasDoEnem.EtapaSemNotaDoEnem";
    public const string EdicaoNaoAdmitida = "NotasDoEnem.EdicaoNaoAdmitida";
    public const string ForaDoPeriodoDaFase = "NotasDoEnem.ForaDoPeriodoDaFase";
    public const string LeiauteIndisponivel = "NotasDoEnem.LeiauteIndisponivel";
    public const string EdicaoSemInscritos = "NotasDoEnem.EdicaoSemInscritos";
    public const string ArquivoVazio = "NotasDoEnem.ArquivoVazio";
    public const string ArquivoGrandeDemais = "NotasDoEnem.ArquivoGrandeDemais";
    public const string TipoDeArquivoNaoAceito = "NotasDoEnem.TipoDeArquivoNaoAceito";
    public const string ParteDoEnvioNaoInformada = "NotasDoEnem.ParteDoEnvioNaoInformada";
    public const string RetornoNaoCorrespondeAParte = "NotasDoEnem.RetornoNaoCorrespondeAParte";
    public const string RetornoDeEnvioSuperado = "NotasDoEnem.RetornoDeEnvioSuperado";
    public const string ArquivoDepoisDaPublicacao = "NotasDoEnem.ArquivoDepoisDaPublicacao";
    public const string EscolhaDaLinhaDepoisDaPublicacao = "NotasDoEnem.EscolhaDaLinhaDepoisDaPublicacao";
    public const string ParteDoEnvioNaoEncontrada = "NotasDoEnem.ParteDoEnvioNaoEncontrada";

    public const string EnvioAoInepNaoEncontrado = "NotasDoEnem.EnvioAoInepNaoEncontrado";
    public const string LoteNaoEncontrado = "NotasDoEnem.LoteNaoEncontrado";
    public const string ConflitoNaoEncontrado = "NotasDoEnem.ConflitoNaoEncontrado";
    public const string ArquivoForaDoLeiaute = "NotasDoEnem.ArquivoForaDoLeiaute";
    public const string CodigoDeSituacaoDesconhecido = "NotasDoEnem.CodigoDeSituacaoDesconhecido";
    public const string InscricoesEmAndamento = "NotasDoEnem.InscricoesEmAndamento";
    public const string OfertaDeInscricaoForaDoEdital = "NotasDoEnem.OfertaDeInscricaoForaDoEdital";
    public const string ConflitoDeImportacaoQueNaoVale = "NotasDoEnem.ConflitoDeImportacaoQueNaoVale";
    public const string EscolhaRepetida = "NotasDoEnem.EscolhaRepetida";
    public const string JustificativaDaEscolhaInvalida = "NotasDoEnem.JustificativaDaEscolhaInvalida";
    public const string LinhaEliminadaNoCurso = "NotasDoEnem.LinhaEliminadaNoCurso";
    public const string LinhaForaDoConflito = "NotasDoEnem.LinhaForaDoConflito";
}
