namespace Unifesspa.UniPlus.Ingresso.Application.UnitTests;

using Microsoft.Extensions.Time.Testing;

using NSubstitute;

using Unifesspa.UniPlus.Ingresso.Application.Commands.Chamadas;
using Unifesspa.UniPlus.Ingresso.Application.Services.Chamadas;
using Unifesspa.UniPlus.Ingresso.Domain.Interfaces;
using Unifesspa.UniPlus.Ingresso.TestSupport.Cenarios;
using Unifesspa.UniPlus.Kernel.Domain.OfertasDeCurso;
using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Contracts;

/// <summary>
/// Uma fase em chamadas com dois cursos e um resultado definitivo montado, com as portas da Seleção substituídas. Cada
/// teste muda só o que quer provar.
/// </summary>
internal sealed class CenarioDaProposta
{
    public static readonly DateTimeOffset Agora = new(2027, 1, 29, 12, 0, 0, TimeSpan.Zero);
    public static readonly Guid Processo = Guid.CreateVersion7();
    public static readonly Guid Fase = Guid.CreateVersion7();
    public static readonly Guid Engenharia = Guid.CreateVersion7();
    public static readonly Guid Medicina = Guid.CreateVersion7();
    public static readonly Guid PrimeiraInscricao = Guid.CreateVersion7();
    public static readonly Guid SegundaInscricao = Guid.CreateVersion7();
    public static readonly Guid TerceiraInscricao = Guid.CreateVersion7();
    public static readonly ChaveLocal Chave = ChaveLocal.Criar("habilitacao").Value;

    public CenarioDaProposta()
    {
        NaFase(organizadaEmChamadas: true);
        ComReserva(0);
        ComResultado(Classificacao());
        Atos.ConferirAsync(Arg.Any<PedidoDoAtoDaChamada>(), Arg.Any<CancellationToken>()).Returns(Result<IReadOnlyList<FieldError>>.Success([]));
        Atos.RegistrarAsync(Arg.Any<PedidoDoAtoDaChamada>(), Arg.Any<Guid>(), Arg.Any<Guid>(), Arg.Any<CancellationToken>())
            .Returns(Result<IReadOnlyList<object>>.Success([MensagemDoAto]));
    }

    /// <summary>O que o registro do ato pede para enviar com a gravação.</summary>
    public static object MensagemDoAto { get; } = new();

    public static AtoInformadoNaChamada Ato { get; } =
        new("5/2027", new DateOnly(2027, 1, 29), "Diretora da CGA", Guid.CreateVersion7(), [new AnexoDoAtoDaChamada(Guid.CreateVersion7(), "lista")]);

    public IAtoDaChamada Atos { get; } = Substitute.For<IAtoDaChamada>();

    public IFaseNaVersaoVigente Fases { get; } = Substitute.For<IFaseNaVersaoVigente>();

    public IClassificacaoDefinitivaPublicada Classificacoes { get; } = Substitute.For<IClassificacaoDefinitivaPublicada>();

    /// <summary>Lê a proposta do cenário, com as chamadas informadas como as já publicadas.</summary>
    public LeituraDaProposta Leitura(IChamadaRepository chamadas) =>
        new(Fases, chamadas, new MontagemDaProposta(Fases, Classificacoes), new FakeTimeProvider(Agora));

    public Guid Versao { get; set; } = Guid.CreateVersion7();

    public static ClassificadoParaAVaga Classificado(
        Guid inscricao, Guid curso, string modalidade, int ordem, string? modalidadeDaVaga = null) =>
        new(inscricao, curso, modalidade, modalidadeDaVaga ?? modalidade, ordem,
            new DesempenhoDoClassificado(ordem, "800.02", AcrescimoAplicado: null));

    /// <summary>
    /// Medicina classifica duas pessoas, a segunda numa vaga remanejada de LB_Q; Engenharia, uma. Os itens chegam fora
    /// da ordem em que a proposta os mostra.
    /// </summary>
    public static ClassificacaoDefinitiva Classificacao() => new(
        Guid.CreateVersion7(),
        [
            Classificado(SegundaInscricao, Medicina, "LB_PPI", 2, modalidadeDaVaga: "LB_Q"),
            Classificado(TerceiraInscricao, Engenharia, "AC", 1),
            Classificado(PrimeiraInscricao, Medicina, "AC", 1),
        ],
        [new VagasDoCurso(Medicina, 40, 38), new VagasDoCurso(Engenharia, 30, 29)]);

    public static FaseNaVersaoVigente FaseLida(Guid versao, bool organizadaEmChamadas = true, string? dadoDoFada = null, bool dependeDoVinculo = false) =>
        new(Chave, organizadaEmChamadas, versao, [Oferta(Medicina, "MEDICINA_MARABA"), Oferta(Engenharia, "ENGENHARIA_MARABA")],
            dadoDoFada, dependeDoVinculo);

    public void NaFase(bool organizadaEmChamadas) =>
        Fases.LerAsync(Processo, Fase, Agora, Arg.Any<CancellationToken>())
            .Returns(Result<FaseNaVersaoVigente>.Success(FaseLida(Versao, organizadaEmChamadas)));

    /// <summary>A versão do edital aplica o FADA e cita o dado que decide quem o recebe.</summary>
    public void ComFada(string dadoDeElegibilidade) =>
        Fases.LerAsync(Processo, Fase, Agora, Arg.Any<CancellationToken>())
            .Returns(Result<FaseNaVersaoVigente>.Success(FaseLida(Versao, dadoDoFada: dadoDeElegibilidade)));

    /// <summary>A versão do edital pede, na fase, um documento que depende do vínculo ativo de graduação.</summary>
    public void ComDocumentoQueDependeDoVinculo() =>
        Fases.LerAsync(Processo, Fase, Agora, Arg.Any<CancellationToken>())
            .Returns(Result<FaseNaVersaoVigente>.Success(FaseLida(Versao, dependeDoVinculo: true)));

    public void ComReserva(long pessoasPorVaga) =>
        Fases.PessoasDaReservaAsync(Processo, Fase, Agora, 1, 1, Arg.Any<CancellationToken>())
            .Returns(Result<long>.Success(pessoasPorVaga));

    public void ComResultado(ClassificacaoDefinitiva classificacao) =>
        ComDefinitivo(new DefinitivoPublicado(SituacaoDoDefinitivo.ComCalculo, classificacao));

    public void ComDefinitivo(DefinitivoPublicado definitivo) =>
        Classificacoes.LerAsync(Processo, Arg.Any<CancellationToken>()).Returns(definitivo);

    public void SemResultado(SituacaoDoDefinitivo situacao) => ComDefinitivo(new DefinitivoPublicado(situacao, null));

    private static OfertaNaVersaoVigente Oferta(Guid id, string codigo) => new(
        id,
        CopiaDaOferta(codigo),
        [new ModalidadeNaOferta("AC", "Ampla concorrência"), new ModalidadeNaOferta("LB_PPI", "Cota PPI"), new ModalidadeNaOferta("LB_Q", "Cota quilombola")]);

    private static CopiaDaOfertaDeCurso CopiaDaOferta(string codigo) =>
        new CopiaDaOfertaDeCursoDeTeste { Codigo = codigo }.Construir();
}
