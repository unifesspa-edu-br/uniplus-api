namespace Unifesspa.UniPlus.Selecao.Application.DTOs.Recursos;

using System.ComponentModel;

using Unifesspa.UniPlus.Selecao.Application.DTOs.Comprovantes;

/// <summary>O comprovante de uma versão do recurso, pronto para exibir, com o texto da versão do edital que rege o prazo.</summary>
/// <param name="NumeroInscricao">O número da inscrição de quem recorreu.</param>
/// <param name="Nome">O nome da pessoa, o social quando ela o prefere.</param>
/// <param name="Processo">O nome do processo seletivo.</param>
/// <param name="Resultado">O nome do resultado contestado.</param>
/// <param name="Versao">O número da versão, a partir de 1.</param>
/// <param name="Vale">Se esta é a versão que vale: a última enviada.</param>
/// <param name="ApresentadaEm">O instante em que o sistema recebeu esta versão.</param>
/// <param name="CodigoDeVerificacao">O código que confirma o conteúdo desta versão.</param>
/// <param name="Decisoes">Os nomes das decisões contestadas.</param>
/// <param name="Secoes">As respostas, nas seções do formulário.</param>
/// <param name="Termos">Os termos aceitos.</param>
/// <param name="Documentos">Os arquivos que constam desta versão.</param>
public sealed record ComprovanteDoRecursoDto(
    string NumeroInscricao,
    string Nome,
    string Processo,
    string Resultado,
    int Versao,
    bool Vale,
    DateTimeOffset ApresentadaEm,
    string CodigoDeVerificacao,
    IReadOnlyList<string> Decisoes,
    [property: Description("As seções do formulário do recurso, com todas as perguntas. A pergunta facultativa sem resposta aparece sem o campo valor.")] IReadOnlyList<SecaoDoComprovanteDto> Secoes,
    IReadOnlyList<TermoAceitoDoComprovanteDto> Termos,
    [property: Description("Os arquivos que constam desta versão. O recurso continua valendo quando um deles é recusado ou não é recebido.")] IReadOnlyList<DocumentoDoComprovanteDoRecursoDto> Documentos);
