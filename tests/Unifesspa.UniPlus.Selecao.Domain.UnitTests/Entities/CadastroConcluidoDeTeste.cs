namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.Entities;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas.AnaliseDosDocumentos;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.CadastroDeReserva;
using Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.Bancas.AnaliseDosDocumentos;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>Um cadastro fictício com uma pessoa avaliadora, e pareceres prontos para gravar.</summary>
internal sealed class CadastroConcluidoDeTeste
{
    internal static readonly DateTimeOffset Instante = new(2027, 2, 2, 12, 0, 0, TimeSpan.Zero);
    internal static readonly PessoaDaBanca Presidencia = new("emissor-da-presidencia", "presidencia");
    internal static readonly TextoSensivelCifrado Justificativa = TextoSensivelCifrado.Reidratar([1, 2, 3]);
    internal static readonly ParecerConferido Conferido = ParecerDeTeste.Conferir(ParecerDeTeste.TudoAceito()).Value!;

    internal AvaliacaoDaConvocacao Avaliacao { get; } = AvaliacaoLivre();

    internal DesignacaoNaBanca Avaliadora { get; } = Designacao("avaliadora");

    internal AtribuicaoDaAvaliacao Atribuicao { get; }

    internal CadastroConcluidoDeTeste() => Atribuicao = Avaliacao.Assumir(Avaliadora, Instante).Value!;

    internal static AvaliacaoDaConvocacao AvaliacaoLivre() => AvaliacaoDaConvocacao.Do(EncaminhamentoDaConvocacao.Criar(
        new(Guid.CreateVersion7(), NumeroDaChamada.Criar(1).Value!, Guid.CreateVersion7(), Guid.CreateVersion7()),
        new(Guid.CreateVersion7(), Guid.CreateVersion7(), "LB_Q"), Guid.CreateVersion7(), Guid.CreateVersion7(), Instante));

    internal static DesignacaoNaBanca Designacao(string conta) => DesignacaoNaBanca.Criar(Guid.CreateVersion7(),
        new PessoaDaBanca("emissor-de-teste", conta), TitularidadeNaBanca.Titular, FuncaoNaBanca.Integrante, Instante);

    /// <summary>O conteúdo cifrado do parecer conferido, com um byte diferente em cada registro.</summary>
    internal static ParecerCifrado Cifrado() => new(
        Guid.CreateVersion7(),
        ConteudoCifradoDoParecer.Reidratar([100]),
        [.. Conferido.Itens.Select((decisao, indice) => new ItemCifradoDoParecer(
            Guid.CreateVersion7(), decisao.Item.ItemId, Guid.CreateVersion7(), ConteudoCifradoDoParecer.Reidratar([(byte)(indice + 1)])))],
        ConteudoCifradoDasMarcacoes.Reidratar([200]));

    internal static Guid[] Lidos(ParecerCifrado cifrado) => [.. cifrado.Itens.Select(static item => item.ComprovanteId)];

    internal ParecerDaBanca Concluir(ParecerDaBanca? ultimoParecer = null) =>
        ConcluirCom(Cifrado(), ultimoParecer).Value!;

    internal Result<ParecerDaBanca> ConcluirCom(ParecerCifrado cifrado, ParecerDaBanca? ultimoParecer = null) =>
        Avaliacao.Concluir(Avaliadora, Conferido, cifrado, Lidos(cifrado), ultimoParecer, Instante);

    internal DevolucaoDaAvaliacao Devolver() => Avaliacao.Devolver(Guid.CreateVersion7(), Presidencia, Justificativa, Instante).Value!;
}
