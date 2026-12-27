namespace Unifesspa.UniPlus.Selecao.IntegrationTests.NotasDoEnem;

using Microsoft.Extensions.DependencyInjection;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Kernel.Domain.OfertasDeCurso;
using Unifesspa.UniPlus.Regras.Services;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Vagas;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Inscricoes;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading;
using Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos;
using Unifesspa.UniPlus.Testes.Compartilhado;

/// <summary>
/// A variante com as cotas da Lei 12.711: cada oferta tem a ampla concorrência, as oito cotas e a reserva para pessoa com
/// deficiência (<c>AC_PCD</c>), e o preenchimento das vagas segue as regras da lei para esse conjunto.
/// </summary>
internal static partial class ProcessoDoEnemPublicadoDeTeste
{
    private const int VagasPorOfertaComCotas = 48;
    private const string PerguntaDaReservaPcd = "CONCORRER_PCD";

    /// <summary>O processo publicado e divulgado com as ofertas dadas, com a pessoa de teste na presidência da banca.</summary>
    /// <returns>O processo, com as duas primeiras ofertas no lugar das ofertas do processo de teste comum.</returns>
    public static async Task<Publicado> SemearEPublicarComCotasAsync(CascadingFixture fixture, IReadOnlyList<Guid> ofertas, int vagasPorOferta = VagasPorOfertaComCotas)
    {
        ArgumentNullException.ThrowIfNull(fixture);
        ArgumentNullException.ThrowIfNull(ofertas);
        await TiposDeAtoSeeder.SemearAsync(fixture.Factory.Services);
        (Publicado publicado, Guid documentoId) = await SemearComCotasAsync(fixture, ofertas, vagasPorOferta);
        await DivulgarAsync(fixture, publicado.ProcessoId, documentoId);
        await DesignarAsync(fixture, publicado.ProcessoId, PresidenteDeTeste, FuncaoNaBanca.Presidencia);
        return publicado;
    }

    private static async Task<(Publicado Publicado, Guid DocumentoId)> SemearComCotasAsync(CascadingFixture fixture, IReadOnlyList<Guid> ofertas, int vagasPorOferta)
    {
        Guid etapa = Guid.Empty;
        await using AsyncServiceScope scope = fixture.Factory.Services.CreateAsyncScope();
        UniPlusDbContext db = scope.ServiceProvider.GetRequiredService<UniPlusDbContext>();
        Dictionary<string, ReferenciaRegra> regras = await RegrasAsync(db);
        (ProcessoSeletivo processo, DocumentoAPublicar documento) = await ProcessoSeletivoPublicavelSeeder.SemearAsync(db,
            OpcoesComNotaDoEnemDaBanca(p => etapa = ConfigurarEnemComCotas(p, ofertas, regras, vagasPorOferta)));
        return (new Publicado(processo.Id, etapa, ofertas[0], ofertas[1]), documento.Id);
    }

    private static Guid ConfigurarEnemComCotas(ProcessoSeletivo processo, IReadOnlyList<Guid> ofertas, Dictionary<string, ReferenciaRegra> regras, int vagasPorOferta)
    {
        Guid etapa = ConfigurarEnem(processo, [.. ofertas.Select((oferta, indice) => DistribuicaoComCotas(oferta, indice, regras, vagasPorOferta))], regras);
        // A banca já tinha o filtro só com a ampla concorrência: passa a ter as modalidades das ofertas.
        Cenarios.PublicoDasEtapasDeTeste.DeclararBancas(processo, substituir: true);
        PerguntarSobreAsCotas(processo);
        Exigir(processo.DefinirRegrasDerivacao([ExemploDeProcessoSeletivoProcessoRico.DerivacaoDoEgressoDeEscolaPublica()]));
        Exigir(processo.DefinirFada(false, null));
        DeclararPreenchimentoComCotas(processo);
        return etapa;
    }

    // A regra das cotas cita a opção por escola pública, e a da reserva, a opção pela reserva: o formulário pergunta as duas.
    private static void PerguntarSobreAsCotas(ProcessoSeletivo processo)
    {
        DadoColetado[] itens = ItensDoEnem();
        int ordem = itens.Max(static item => item.Ordem) + 1;
        Exigir(processo.DefinirItens(
        [
            .. itens,
            ProcessoComMatrizDaLeiDeTeste.Booleano(OpcaoPelasCotasDaLei.DadoConcorrerEscolaPublica, ordem),
            ProcessoComMatrizDaLeiDeTeste.Booleano(PerguntaDaReservaPcd, ordem + 1),
        ]));
    }

    private static void DeclararPreenchimentoComCotas(ProcessoSeletivo processo) =>
        Exigir(processo.DefinirPreenchimentoDasVagas(RegrasDoPreenchimentoDeTeste.Declarado(
            PreenchimentoFederalDeTeste.Regra(RegraDeOcupacaoDasVagas.Lei12711ComAmplaConcorrenciaEPessoaComDeficiencia.Codigo(), "v2"),
            PreenchimentoFederalDeTeste.Regra(RegraDoQuadroDeRemanejamento.Lei12711ComAmplaConcorrenciaEPessoaComDeficiencia.Codigo()))));

    private static ConfiguracaoDistribuicaoVagas DistribuicaoComCotas(Guid oferta, int indice, Dictionary<string, ReferenciaRegra> regras, int vagasPorOferta) =>
        ConfiguracaoDistribuicaoVagas.Criar(oferta, VagasComCotas(regras, vagasPorOferta), new DadosDaOfertaNoCadastro
        {
            OfertaCurso = CursoFicticio(indice),
            GrupoAreaEnem = indice % 2 == 0 ? ("TECNOLOGICA", "Tecnológica") : ("HUMANISTICA_I", "Humanística I"),
        }).Value!;

    private static DistribuicaoDeVagasDeclarada VagasComCotas(Dictionary<string, ReferenciaRegra> regras, int vagasPorOferta) => new()
    {
        VagasOfertadasBase = vagasPorOferta,
        PercentualDaReservaLegal = 0.5m,
        RegraDeDistribuicao = Copiar(regras[RegraDeDistribuicaoDeVagas.Lei12711ComAmplaConcorrenciaEPessoaComDeficiencia.Codigo()]),
        RegraDeAjuste = Copiar(regras[RegraDeAjusteDaDistribuicaoDeVagas.AjusteDoTotalPeloArtigo11.Codigo()]),
        ReferenciaDemografica = ReferenciaReservaDemograficaSnapshot.Criar(
            Guid.CreateVersion7(), "Censo IBGE 2022", 78.55m, 1.20m, 8.40m, "Lei 12.711/2012 art. 3º").Value!,
        Modalidades = [.. ProcessoSeletivoPublicacaoSeeder.ModalidadesDaOfertaFederal(), ReservaPcd()],
    };

    // Duas vagas retiradas da ampla concorrência, a que voltam quando sobram.
    private static ModalidadeSelecionada ReservaPcd() => ModalidadeSelecionada.Criar(
        ModalidadesNoCadastroDeTeste.Da("AC_PCD", NaturezaLegalModalidade.AcaoAfirmativa, ComposicaoVagasModalidade.RetiradaDeOutraModalidade) with
        {
            ComposicaoOrigemCodigo = "AC",
            RegraRemanejamento = RegraRemanejamentoModalidade.DestinoUnico,
            RemanejamentoDestino = "AC",
            RegraDeAplicabilidade = ProcessosDeInscricaoDeTeste.Clausulas([(PerguntaDaReservaPcd, true)]),
            BaseLegal = "Res. Unifesspa 532/2021",
        }, 2).Value!;

    private static CopiaDaOfertaDeCurso CursoFicticio(int indice) => CopiaDaOfertaDeCurso.Criar(
        $"CURSO_FICTICIO_{indice}", $"Curso fictício {indice}", "Bacharelado", "Campus Universitário de Marabá", "Marabá", "INTEGRAL",
        ["MATUTINO", "VESPERTINO"]).Value!;
}
