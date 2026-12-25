namespace Unifesspa.UniPlus.Selecao.Application.Services.Convocacoes;

using Domain.Entities;
using Domain.ValueObjects;

/// <summary>O envio enquanto se confere: as respostas e os endereços conferidos no Geo.</summary>
internal sealed record EnvioEmConferencia(PreenchimentoAbertoDaConvocacao Aberto, RespostasDoEnvio Respostas, ConferenciaDosEnderecos Endereco)
{
    /// <summary>O que se avalia: o formulário inteiro como ficaria gravado, com os documentos já verificados.</summary>
    public RespostasEmPreenchimento ParaAvaliar(ArquivosDaInscricao arquivos) =>
        RespostasEmPreenchimento.DoCorpo(Aberto.Preenchimento.Conteudo.Preenchimento, Respostas.Recebido, Aberto.Contexto.Admitidas) with
        {
            Concluido = true,
            Apresentacoes = arquivos.ApresentacoesVerificadas(),
        };
}

/// <summary>O envio conferido, com os documentos que contam nele e os municípios conferidos, para gravar e emitir o comprovante.</summary>
internal sealed record EnvioConferidoDaConvocacao(
    EnvioEmConferencia Entrada, ArquivosDaInscricao Arquivos, CorrecoesDaInscricao Correcoes,
    ResultadoDaAvaliacaoDaInscricao Avaliacao, ResultadoDaConferenciaDosMunicipios Municipios)
{
    /// <summary>O que chegou no corpo, sem as opções de curso, que são da inscrição.</summary>
    public PreenchimentoDoCandidato Recebido() => PreenchimentoDoCandidato
        .ParaValidacao(OpcoesDeCursoDaInscricao.Reidratar(null, null),
            Entrada.Respostas.Recebido.Respostas, Entrada.Respostas.Recebido.Grupos, Entrada.Respostas.Recebido.Aceites)
        .ComAvaliacao(Avaliacao.Formulario);

    /// <summary>
    /// Nenhum dado calculado da pessoa sai deste formulário, porque o nascimento e o endereço residencial são da inscrição. As
    /// definições são as dos dados calculados de cada membro da família.
    /// </summary>
    public ApuracaoDoEnvio Apuracao() => new(
        Avaliacao, DerivadosCalculados.Nenhum.Valores, DerivadosDoSistemaInscricao.DefinicoesDasRespostas, Arquivos.Verificados(),
        new MunicipiosConferidos(Municipios.Nomes, Entrada.Endereco.Cidades, DerivadosCalculados.Nenhum.Nomes))
    {
        Vinculo = Entrada.Aberto.Pedido.Vinculo.Verificado,
        DocumentosAnexadosSemAceite = Arquivos.AnexadosSemAceite(),
    };
}
