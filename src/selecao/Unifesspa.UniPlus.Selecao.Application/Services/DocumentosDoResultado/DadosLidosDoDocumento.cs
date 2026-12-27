namespace Unifesspa.UniPlus.Selecao.Application.Services.DocumentosDoResultado;

using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.DocumentosDoResultado;

/// <summary>Tudo o que o documento do resultado de um cálculo precisa do banco, como está gravado: nenhum nome foi decifrado.</summary>
/// <param name="Dados">O cálculo e o que ele não guarda. As inscrições vêm sem o nome de exibição.</param>
/// <param name="ResumoSemAssinantes">O SHA-256 dos dados de que o documento depende, sem quem o assina; muda quando qualquer um deles muda.</param>
/// <param name="Nomes">Os dados de nome das inscrições; vazio quando a versão publicada não divulga o nome.</param>
/// <param name="Resultado">O processo e o item do edital, na versão que o cálculo usou.</param>
/// <param name="CasasDaNota">As casas decimais da nota final na mesma versão.</param>
internal sealed record DadosLidosDoDocumento(
    DadosDoDocumentoDoResultado Dados, string ResumoSemAssinantes, IReadOnlyList<NomeGravado> Nomes, ResultadoNoDocumento Resultado, int CasasDaNota)
{
    /// <summary>Só a identidade do cálculo: os demais dados são de pessoas e não podem sair em registro nem em mensagem.</summary>
    public override string ToString() => $"Dados do documento do cálculo {Dados.Calculo.Id}";
}
