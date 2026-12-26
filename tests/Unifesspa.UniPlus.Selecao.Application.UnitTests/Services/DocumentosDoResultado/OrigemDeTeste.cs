namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.DocumentosDoResultado;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.Services.DocumentosDoResultado;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Assinantes;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.DocumentosDoResultado;

/// <summary>Uma origem de documento sem banco: o teste diz o que ela lê, o que ela recusa e o que acontece em cada passo dela.</summary>
internal sealed class OrigemDeTeste(List<string> passos) : IOrigemDoDocumento
{
    internal static readonly Guid Inscricao = Guid.CreateVersion7();

    internal static AssinantesDaEmissao Assinantes { get; } = AssinantesDaEmissao.Criar(
    [
        new AssinanteApto(1, "conta-ficticia-um", "Pessoa Fictícia Um"), new AssinantePulado(2, CausaDoAssinantePulado.Inativo),
        new AssinanteApto(3, "conta-ficticia-tres", "Pessoa Fictícia Três"),
    ]);

    /// <summary>Faz o papel dos dados lidos: trocá-lo é o mesmo que os dados terem mudado.</summary>
    internal string Resumo { get; set; } = "dados-do-pedido";
    internal bool Atual { get; set; } = true;
    internal Result<AssinantesDaEmissao> Reconferencia { get; set; } = Result<AssinantesDaEmissao>.Success(Assinantes);
    internal DomainError? FalhaNaLeitura { get; set; }
    internal Exception? FalhaNaMontagem { get; set; }
    internal Action AoTravarPedido { get; set; } = static () => { };
    internal Action AoTravarFim { get; set; } = static () => { };
    internal Action AoConferirSeContinuaAtual { get; set; } = static () => { };

    internal DateTimeOffset? InstanteDaReconferencia { get; private set; }
    internal IReadOnlyDictionary<Guid, string>? NomesRecebidos { get; private set; }
    internal AssinantesDaEmissao? AssinantesRecebidos { get; private set; }

    public Task TravarPedidoAsync(Guid processoId, CancellationToken cancellationToken)
    {
        passos.Add("travar o pedido");
        AoTravarPedido();
        return Task.CompletedTask;
    }

    public Task<Result<AssinantesDaEmissao>> ReconferirAsync(PedidoConferido pedido, DateTimeOffset instante, CancellationToken cancellationToken)
    {
        passos.Add("reconferir");
        InstanteDaReconferencia = instante;
        return Task.FromResult(Reconferencia);
    }

    public Task<Result<DadosDaOrigem>> LerAsync(DocumentoDoResultado documento, CancellationToken cancellationToken) => Task.FromResult(
        FalhaNaLeitura is { } falha ? Result<DadosDaOrigem>.Failure(falha) : Result<DadosDaOrigem>.Success(new Dados(this, Resumo)));

    public Task TravarFimAsync(Guid processoId, CancellationToken cancellationToken)
    {
        AoTravarFim();
        return Task.CompletedTask;
    }

    public Task<bool> ContinuaAtualAsync(DocumentoDoResultado documento, CancellationToken cancellationToken)
    {
        AoConferirSeContinuaAtual();
        return Task.FromResult(Atual);
    }

    private sealed class Dados(OrigemDeTeste origem, string resumo) : DadosDaOrigem
    {
        public override string ResumoSemAssinantes => resumo;

        public override IReadOnlyList<NomeGravado> Nomes { get; } = [new(Inscricao, "NOME", "\"Pessoa Fictícia\"", Cifrado: false)];

        public override IReadOnlyList<ArquivoAConverter> Montar(IReadOnlyDictionary<Guid, string> nomes, AssinantesDaEmissao assinantes)
        {
            if (origem.FalhaNaMontagem is { } falha)
                throw falha;
            (origem.NomesRecebidos, origem.AssinantesRecebidos) = (nomes, assinantes);
            return
            [
                Arquivo(AnexoDoResultado.Classificacao, "classificacao.pdf"), Planilha(AnexoDoResultado.Classificacao, "classificacao.ods"),
                Arquivo(AnexoDoResultado.ListaDeEspera, "lista-de-espera.pdf"), Planilha(AnexoDoResultado.ListaDeEspera, "lista-de-espera.ods"),
            ];
        }

        private static ArquivoDePlanilhaAConverter Planilha(AnexoDoResultado anexo, string nome) =>
            new(anexo, nome, [Inscricao], new PlanilhaDoResultado(nome, "Anexo", [new("Curso", 50)], [["Curso fictício"]]));

        private static ArquivoPdfAConverter Arquivo(AnexoDoResultado anexo, string nome) =>
            new(anexo, 1, 1, nome, [Inscricao], () => new DocumentoComTabelas(
                nome, OrientacaoDaPagina.EmPe, [], new("Cidade Fictícia/PA, 1º de dezembro de 2026", ["Pessoa Fictícia Um"])));
    }
}
