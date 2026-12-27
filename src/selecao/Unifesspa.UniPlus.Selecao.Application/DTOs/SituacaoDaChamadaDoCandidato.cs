namespace Unifesspa.UniPlus.Selecao.Application.DTOs;

using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;

/// <summary>Em que ponto está a confirmação de interesse do candidato em uma chamada, no instante da consulta (UNI-REQ-0503).</summary>
public enum SituacaoDaChamadaDoCandidato
{
    [CodigoDeContrato("AINDA_NAO_ABERTO", "Prazo ainda não aberto", Descricao = "O prazo está definido e ainda não começou.")]
    AindaNaoAberto = 1,
    [CodigoDeContrato("ABERTO", "Prazo aberto", Descricao = "O candidato ainda não confirmou e pode confirmar até o fim do prazo.")]
    Aberto,
    [CodigoDeContrato("ENCERRADO", "Prazo encerrado", Descricao = "O prazo terminou sem a confirmação do candidato, que perde o direito de concorrer às vagas remanescentes.")]
    Encerrado,
    [CodigoDeContrato("CONFIRMADA", "Interesse confirmado", Descricao = "O candidato confirmou o interesse nesta chamada. A confirmação continua disponível depois do fim do prazo.")]
    Confirmada,
    [CodigoDeContrato("JA_CONVOCADA", "Já convocado", Descricao = "O candidato já foi convocado no processo seletivo e não precisa confirmar o interesse.")]
    JaConvocada,
}
