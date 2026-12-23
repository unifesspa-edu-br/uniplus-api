namespace Unifesspa.UniPlus.Selecao.Application.Services.Comprovantes;

using Unifesspa.UniPlus.Selecao.Application.DTOs.Comprovantes;

/// <summary>
/// O comprovante montado para a visão indicada nos insumos: o texto vem da versão fixada da inscrição e os valores, do próprio
/// comprovante, de modo que o documento emitido não muda com a retificação do edital. Nada daqui lê o que o certame serve hoje.
/// </summary>
internal static class ComprovanteDoTitular
{
    public static ComprovanteDaInscricaoDto Montar(InsumosDoComprovante insumos)
    {
        ArgumentNullException.ThrowIfNull(insumos);
        DadosDaVersao dados = DadosDaVersao.De(insumos.Envelope);

        return new()
        {
            Candidato = CandidatoDoComprovante.De(insumos.Lido),
            Inscricao = MontarInscricao(insumos),
            Processo = insumos.Processo,
            EscolhasDeCurso = OpcoesDeCursoDoComprovante.Montar(insumos),
            Formulario = FormularioDoComprovante.De(insumos.Lido, dados, dados.Grupos),
        };
    }

    private static InscricaoNoComprovanteDto MontarInscricao(InsumosDoComprovante insumos) => new()
    {
        InscricaoId = insumos.Inscricao.Id,
        Numero = insumos.Posicao.Numero,
        Total = insumos.Posicao.Total,
        Vale = insumos.Posicao.Vale,
        NumeroAnterior = insumos.Posicao.NumeroAnterior,
        NumeroSeguinte = insumos.Posicao.NumeroSeguinte,
        Envio = EnvioDoComprovante.De(insumos.Comprovante),
        Cancelamento = insumos.Cancelamento,
        PrazoDaCorrecao = insumos.Prazo,
    };
}
