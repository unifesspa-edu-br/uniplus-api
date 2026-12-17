namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Services;

using AwesomeAssertions;

using Unifesspa.UniPlus.Selecao.Application.Services;
using Unifesspa.UniPlus.Selecao.Domain.Services;

public sealed class DescricaoDaEvidenciaDoInepTests
{
    public static TheoryData<EvidenciaDoRetornoDoInep, string> Descricoes => new()
    {
        { EvidenciaDoRetornoDoInep.EdicaoNaoIndicada(2025), "A edição 2025 não foi indicada na inscrição." },
        { EvidenciaDoRetornoDoInep.InscricoesAindaAbertas(2025), "A consulta aguarda o encerramento das inscrições e um envio posterior." },
        { EvidenciaDoRetornoDoInep.InscricaoForaDoUltimoEnvio(2025), "A inscrição não consta no último envio da edição 2025." },
        { EvidenciaDoRetornoDoInep.ConsultaIncompleta(2025, 1, 3), "O retorno da edição 2025 tem 1 de 3 partes recebidas." },
        { EvidenciaDoRetornoDoInep.ConsultaAindaNaoGerada(2025), "A consulta aguarda um envio gerado depois do encerramento das inscrições." },
        { EvidenciaDoRetornoDoInep.ConflitoPendente(2025), "Há conflito pendente no retorno da edição 2025." },
        { EvidenciaDoRetornoDoInep.ComResultado(2025), "Há resultado no retorno do INEP para a edição 2025." },
        { EvidenciaDoRetornoDoInep.SemResultado(2025), "Não há resultado no retorno do INEP para a edição 2025." },
    };

    [Theory]
    [MemberData(nameof(Descricoes))]
    public void Descrever_CadaFormaDaEvidencia_RetornaDescricaoSemDocumento(EvidenciaDoRetornoDoInep evidencia, string descricao)
    {
        string resultado = DescricaoDaEvidenciaDoInep.Descrever(evidencia);

        resultado.Should().Be(descricao);
    }
}
