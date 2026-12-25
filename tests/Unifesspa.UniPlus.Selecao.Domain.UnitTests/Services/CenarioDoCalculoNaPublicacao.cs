namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.Services;

using NSubstitute;

using Unifesspa.UniPlus.Application.Abstractions.Interfaces;
using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.Commands.AtosDoProcesso;
using Unifesspa.UniPlus.Selecao.Application.Queries.ProdutosPrevistos;
using Unifesspa.UniPlus.Selecao.Application.Services;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.ClassificacaoDasInscricoes;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Cronograma;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Publicacao;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Vagas;
using Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.OcupacaoDasVagas;
using Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.Vagas;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static Unifesspa.UniPlus.Selecao.Domain.UnitTests.Entities.ApoioDoCalculoDaClassificacao;
using static Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.ClassificacaoDasInscricoes.ProcessosDeTeste;
using static Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.OrdemDosCandidatos.CandidatosDeTeste;

/// <summary>
/// Um processo do ENEM com inscrições encerradas, em que uma fase divulga o resultado da classificação, e o último cálculo desse
/// resultado, que começa concluído e atualizado. Os dados atuais são os de nenhuma inscrição: a comparação só usa o
/// resumo deles.
/// </summary>
internal sealed class CenarioDoCalculoNaPublicacao
{
    internal static readonly DateTimeOffset Encerradas = CenarioDasEntradasDaClassificacao.Envio.AddDays(31);
    internal static readonly DateTimeOffset EmAndamento = CenarioDasEntradasDaClassificacao.Envio.AddDays(1);
    internal static readonly VagasDeclaradas SemOrdemDeOcupacao = VagasDoCurso(null);

    private static readonly DadosEdital Edital = DadosEdital.Criar("001/2026",
        CenarioDasEntradasDaClassificacao.Envio, CenarioDasEntradasDaClassificacao.Envio.AddDays(30), Identidade(9200)).Value!;

    private readonly IProcessoSeletivoRepository _processos = Substitute.For<IProcessoSeletivoRepository>();
    private readonly IRegistroCodecsEnvelope _codecs = Substitute.For<IRegistroCodecsEnvelope>();
    private readonly IResolvedorFusoInstitucional _fuso = Substitute.For<IResolvedorFusoInstitucional>();

    internal ILeitorDoUltimoCalculoDaClassificacao Ultimos { get; } = Substitute.For<ILeitorDoUltimoCalculoDaClassificacao>();
    internal AvaliacaoDeclarada Avaliacao { get; set; } = Avaliacao(Corte, Falta);
    internal VagasDeclaradas Vagas { get; set; } =
        VagasDoCurso(OfertasDeTeste.Preenchimento([new("AC", 50)], OfertasDeTeste.NaOrdemDeclarada, OfertasDeTeste.NaHora));
    internal FaseCronograma Fase { get; set; } = FaseDoResultado(PapelDaPublicacaoPrevista.Preliminar, TipoMotivoDeDecisao.Classificacao);
    internal DateTimeOffset Instante { get; set; } = Encerradas;
    /// <summary>Se a presidência confirmou o fim da importação das notas e nada foi registrado depois.</summary>
    internal bool ImportacaoConfirmada { get; set; } = true;
    internal UltimoCalculoDaClassificacao Ultimo { get; private set; } = null!;

    internal OcorrenciaDoItemDoEdital Item =>
        OcorrenciaDoItemDoEdital.Criar(Processo, $"fase:{Fase.TipoFaseOrigemId:D}|RESULTADO_CLASSIFICACAO|{Fase.Produtos.Single().Papel!.Value.Codigo()}", 1);

    internal CenarioDoCalculoNaPublicacao()
    {
        _processos.ObterVersoesAsync(Processo, Arg.Any<CancellationToken>()).Returns([]);
        ComFuso(Result<TimeZoneInfo>.Success(TimeZoneInfo.Utc));
        ComUltimo(Registrar(Concluida(), numero: 2));
    }

    /// <summary>Torna o cálculo o último do item, lido com os mesmos dados de agora.</summary>
    internal void ComUltimo(CalculoDaClassificacao calculo) => ComUltimo(new UltimoCalculoDaClassificacao(calculo.Id, calculo.NumeroDoCalculo,
        Versao, calculo.Situacao, ResumoDasEntradas.De(Versao, []), calculo.ResumoDoResultado, calculo.CalculadoEm, VersaoDoCalculoDaClassificacao.Atual));

    internal void ComUltimo(UltimoCalculoDaClassificacao ultimo)
    {
        Ultimo = ultimo;
        Ultimos.LerAsync(Item, Arg.Any<CancellationToken>()).Returns(ultimo);
    }

    internal void SemCalculo() => Ultimos.LerAsync(Item, Arg.Any<CancellationToken>()).Returns((UltimoCalculoDaClassificacao?)null);

    internal void ComFuso(Result<TimeZoneInfo> fuso) => _fuso.Resolver().Returns(fuso);

    internal Guid ProdutoId => Fase.Produtos.Single().Id;

    internal ConfiguracaoVigente Vigente() => new(Versao, 1, Configuracao(), Edital,
        new Dictionary<string, TipoDeAtoCongelado>(), new Dictionary<string, DadoDerivadoCongelado>(), null!);

    internal ItemDeclaradoPelaVersaoVigente Declarado()
    {
        ConfiguracaoVigente vigente = Vigente();
        return new(vigente, ProjecaoDosProdutosPrevistos.ProdutoDeclarado(vigente.Configuracao, ProdutoId)!, new(CadeiasDosProdutosPrevistos.De([]), []));
    }

    internal ConferenciaDoCalculoNaPublicacao Conferencia() => new(Ultimos, new(new(Entradas(), Notas(), Confirmacao(), _fuso)));

    // A apuração da nota do ENEM exige o grupo de áreas do curso.
    private static VagasDeclaradas VagasDoCurso(PreenchimentoDasVagas? preenchimento) => new(
        [ConfiguracaoDistribuicaoVagas.Criar(CursoA, DistribuicaoDeVagasDeTeste.FixadaNoEdital(DistribuicaoDeVagasDeTeste.Fixada("AC", 50)),
            new DadosDaOfertaNoCadastro { GrupoAreaEnem = ("SAUDE_E_BIOLOGICAS", "Saúde e Biológicas"), OfertaCurso = OfertaCursoDeTeste.Medicina }).Value!],
        new(1, false), false, null, null, null, preenchimento);

    private ConfiguracaoPublicada Configuracao()
    {
        FaseCronograma inscricao = FormularioDeTeste.FaseDeInscricao(1);
        FormularioProcesso formulario = FormularioProcesso.Criar(FormularioDeTeste.DeclaradoNoPapel(PapelDoFormularioDeTeste.Inscricao, inscricao.Id),
            CronogramaDoProcesso.Do([inscricao]), null, FormularioDeTeste.Paginas()).Value!;
        return new(new(ConfiguracaoPublicadaDeTeste.Localidade, null, [inscricao, Fase]), Avaliacao, Vagas,
            new([], []), new([], [], [formulario], [], [], [], null), new(null, null), null);
    }

    private LeituraDasEntradasDaClassificacao Entradas()
    {
        ILeitorDasInscricoesParticipantes participantes = Substitute.For<ILeitorDasInscricoesParticipantes>();
        participantes.LerAsync(Processo, Arg.Any<CancellationToken>()).Returns([]);
        return new(participantes, new(new(_processos, _codecs), Substitute.For<ILeitorDasRespostasDasInscricoes>(), new(_processos, _codecs), _fuso),
            Substitute.For<IComprovanteDaInscricaoRepository>());
    }

    private LeituraDaConfirmacaoDaImportacaoDasNotas Confirmacao()
    {
        IConfirmacoesDaImportacaoDasNotasRepository confirmacoes = Substitute.For<IConfirmacoesDaImportacaoDasNotasRepository>();
        ConfirmacaoDaImportacaoDasNotas? confirmacao = ImportacaoConfirmada
            ? ConfirmacaoDaImportacaoDasNotas.Registrar(Processo, Guid.CreateVersion7(),
                new(Guid.CreateVersion7(), Versao, Guid.CreateVersion7()), new("conta-ficticia", null, Encerradas), resumoDasEntradas: null)
            : null;
        confirmacoes.ObterUltimaDaEtapaAsync(default, default, default).ReturnsForAnyArgs(confirmacao);
        ILeitorDosDadosAtuaisDaImportacaoDasNotas dados = Substitute.For<ILeitorDosDadosAtuaisDaImportacaoDasNotas>();
        dados.LerAsync(default, default, default, default).ReturnsForAnyArgs(
            new DadosAtuaisDaImportacaoDasNotas(null, null, null, CenarioDasEntradasDaClassificacao.Envio.AddDays(30)));
        return new(confirmacoes, dados);
    }

    private static LeituraDasNotasDaClassificacao Notas()
    {
        ILeitorDaEvidenciaDoRetornoDoInep retornos = Substitute.For<ILeitorDaEvidenciaDoRetornoDoInep>();
        retornos.LerAsync(Arg.Any<PedidoDaEvidenciaDoRetornoDoInep>(), Arg.Any<CancellationToken>()).Returns([]);
        IAvaliacoesDaEtapaReader avaliacoes = Substitute.For<IAvaliacoesDaEtapaReader>();
        avaliacoes.ListarAsync(Arg.Any<Guid>(), Arg.Any<IReadOnlyCollection<Guid>>(), Arg.Any<CancellationToken>()).Returns(new AvaliacoesDaEtapaLidas([], []));
        ILeitorDosConflitosDoRetornoDoInep conflitos = Substitute.For<ILeitorDosConflitosDoRetornoDoInep>();
        return new(retornos, new(avaliacoes, conflitos));
    }
}
