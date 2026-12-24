namespace Unifesspa.UniPlus.Selecao.Domain.Entities;

using Unifesspa.UniPlus.Kernel.Domain.Interfaces;
using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.CadastroDeReserva;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>O registro de que uma convocação foi a uma banca. Não se altera nem se exclui.</summary>
public sealed class EncaminhamentoDaConvocacao : IForensicEntity
{
    public Guid Id { get; private init; }
    public Guid ProcessoSeletivoId { get; private init; }
    public Guid VersaoConfiguracaoId { get; private init; }
    public Guid BancaId { get; private init; }

    /// <summary>
    /// A primeira banca que o edital declara para esta análise, na versão que a chamada segue. Identifica a análise: cada convocação vai a uma só
    /// banca dela.
    /// </summary>
    public Guid PrimeiraBancaDaAnaliseId { get; private init; }

    /// <summary>A conta de quem indicou a banca; vazia quando o sistema a escolheu.</summary>
    public string? EncaminhadaPor { get; private init; }
    public Guid ChamadaId { get; private init; }
    public NumeroDaChamada NumeroDaChamada { get; private init; } = null!;
    public Guid ConvocacaoId { get; private init; }
    public Guid InscricaoId { get; private init; }
    public string ModalidadeDeOrigemCodigo { get; private init; } = null!;
    public DateTimeOffset EncaminhadaEm { get; private init; }

    private EncaminhamentoDaConvocacao() { }

    private EncaminhamentoDaConvocacao(ChamadaDosConvocados chamada, ConvocacaoDaChamada convocacao, Guid bancaId, Guid primeiraBancaDaAnaliseId, DateTimeOffset encaminhadaEm)
    {
        Id = Guid.CreateVersion7();
        ProcessoSeletivoId = chamada.ProcessoSeletivoId;
        VersaoConfiguracaoId = chamada.VersaoConfiguracaoId;
        BancaId = bancaId;
        PrimeiraBancaDaAnaliseId = primeiraBancaDaAnaliseId;
        ChamadaId = chamada.Id;
        NumeroDaChamada = chamada.Numero;
        ConvocacaoId = convocacao.Id;
        InscricaoId = convocacao.InscricaoId;
        ModalidadeDeOrigemCodigo = convocacao.ModalidadeDeOrigem;
        EncaminhadaEm = encaminhadaEm;
    }

    /// <remarks>A chamada e a convocação vêm da mesma convocação lida do Ingresso, nunca da mensagem nem da requisição.</remarks>
    public static EncaminhamentoDaConvocacao Criar(ChamadaDosConvocados chamada, ConvocacaoDaChamada convocacao, Guid bancaId, Guid primeiraBancaDaAnaliseId, DateTimeOffset encaminhadaEm)
    {
        ArgumentNullException.ThrowIfNull(chamada);
        ArgumentNullException.ThrowIfNull(chamada.Numero, nameof(chamada));
        ArgumentNullException.ThrowIfNull(convocacao);
        ExigirIdentificadores(chamada.Id, chamada.ProcessoSeletivoId, chamada.VersaoConfiguracaoId, convocacao.Id, convocacao.InscricaoId, bancaId, primeiraBancaDaAnaliseId);
        if (!FormatoDoCodigo.TemFormatoValido(convocacao.ModalidadeDeOrigem, ModalidadeDaConvocacaoCopiada.ComprimentoMaximoDoCodigo))
            throw new ArgumentException("O código da modalidade de origem é inválido.", nameof(convocacao));

        return new(chamada, convocacao, bancaId, primeiraBancaDaAnaliseId, encaminhadaEm);
    }

    private static void ExigirIdentificadores(params ReadOnlySpan<Guid> identificadores)
    {
        if (identificadores.Contains(Guid.Empty))
            throw new ArgumentException("Todo identificador do encaminhamento deve ser informado.", nameof(identificadores));
    }
}
