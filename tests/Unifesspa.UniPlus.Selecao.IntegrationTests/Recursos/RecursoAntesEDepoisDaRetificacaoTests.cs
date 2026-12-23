namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Recursos;

using AwesomeAssertions;

using Microsoft.EntityFrameworkCore;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Infrastructure.Canonicalization;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Repositories;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Inscricoes;
using Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos;
using Unifesspa.UniPlus.Testes.Compartilhado;

/// <summary>
/// O recurso contra a classificação de um processo publicado e retificado, com o edital gravado e lido como em produção: a única
/// banca de recursos declara todas as modalidades ofertadas, e por isso recebe o recurso de qualquer pessoa.
/// </summary>
[Trait("Category", "Integration")]
public sealed class RecursoAntesEDepoisDaRetificacaoTests(InscricaoDbFixture fixture) : IClassFixture<InscricaoDbFixture>
{
    private readonly CenarioDeRetificacaoPersistida _editais = new(fixture.CreateDbContext);

    [Fact(DisplayName = "Com a banca de recursos que atende todas as modalidades, chegam a ela o recurso de antes e os de depois da retificação, cada um com a versão que abriu o prazo dele")]
    public async Task RecursosAntesEDepoisDaRetificacao_ChegamABanca()
    {
        ProcessoSeletivo processo = ProcessoComBancaParaTodasAsModalidades.Novo(nameof(RecursosAntesEDepoisDaRetificacao_ChegamABanca));
        VersaoConfiguracao abertura = await _editais.PublicarEPersistirAsync(processo);
        CenarioDoRecursoGravado antes = await NoPrazoAbertoPelaAsync(abertura, PersonasDeTeste.FernandaDrumond);
        CenarioDoRecursoGravado depois = await antes.ComOutraPessoaAsync(PersonasDeTeste.KevinCarvalho);

        EncaminhamentoDoRecurso deAntes = await RecorrerAsync(antes, processo);
        VersaoConfiguracao retificacao = await _editais.RetificarAsync(processo.Id);
        EncaminhamentoDoRecurso deDepois = await RecorrerAsync(depois, processo);
        CenarioDoRecursoGravado noPrazoNovo = await NoPrazoAbertoPelaAsync(retificacao, PersonasDeTeste.ErickIsaacRamos);
        EncaminhamentoDoRecurso doPrazoNovo = await RecorrerAsync(noPrazoNovo, processo);

        ExigirABancaEAVersaoDoPrazo(abertura, retificacao, deAntes, deDepois, doPrazoNovo);
    }

    /// <summary>Os três vão à mesma banca; os dois primeiros seguem a versão que abriu o prazo deles, e o último, a da retificação.</summary>
    private static void ExigirABancaEAVersaoDoPrazo(
        VersaoConfiguracao abertura, VersaoConfiguracao retificacao, params EncaminhamentoDoRecurso[] encaminhamentos)
    {
        Guid banca = BancaDeRecursosQueAtendeTodas(abertura);
        BancaDeRecursosQueAtendeTodas(retificacao).Should().Be(banca, "a retificação mantém a banca e o filtro dela");
        encaminhamentos.Select(static encaminhamento => (encaminhamento.BancaId, encaminhamento.VersaoRegenteId))
            .Should().Equal((banca, abertura.Id), (banca, abertura.Id), (banca, retificacao.Id));
    }

    /// <summary>A única banca de recursos da versão publicada, conferido que o filtro dela é declarado e alcança toda modalidade ofertada.</summary>
    private static Guid BancaDeRecursosQueAtendeTodas(VersaoConfiguracao versao)
    {
        ConfiguracaoPublicada publicada = new EnvelopeCodec().Reidratar(versao).ValorEsperado().Configuracao;
        BancaRequerida banca = publicada.Cronograma.CronogramaFases.SelectMany(static fase => fase.BancasRequeridas)
            .Single(static requerida => requerida.Tipo.Codigo == TipoDeBanca.AnaliseDeRecursos);
        IEnumerable<string>? atendidas = publicada.Cronograma.ConferenciasDasBancas.Buscar(banca.Chave)?.Modalidades?
            .Select(static modalidade => modalidade.Codigo);
        publicada.Vagas.ModalidadesOferecidas.Should().HaveCountGreaterThan(1);
        atendidas.Should().BeEquivalentTo(publicada.Vagas.ModalidadesOferecidas);
        return banca.Id;
    }

    private async Task<CenarioDoRecursoGravado> NoPrazoAbertoPelaAsync(VersaoConfiguracao versao, Cpf pessoa)
    {
        await using UniPlusDbContext contexto = fixture.CreateDbContext();
        Guid documento = await contexto.DocumentosAPublicar.Where(confirmado => confirmado.ProcessoSeletivoId == versao.ProcessoSeletivoId)
            .Select(static confirmado => confirmado.Id).FirstAsync();
        return await CenarioDoRecursoGravado.NoProcessoAsync(
            fixture, new() { Processo = versao.ProcessoSeletivoId, Versao = versao.Id, Documento = documento }, pessoa);
    }

    /// <summary>Apresenta o recurso, entrega a mensagem ao consumidor e devolve o encaminhamento do julgamento que ele abriu.</summary>
    private async Task<EncaminhamentoDoRecurso> RecorrerAsync(CenarioDoRecursoGravado cenario, ProcessoSeletivo processo)
    {
        RecursoApresentado recurso = await cenario.GravarAsync(CenarioDoRecursoGravado.Envio(
            CenarioDoRecursoGravado.Texto, ProcessoComBancaParaTodasAsModalidades.Classificacao(processo)));
        await ConsumirAsync(recurso);

        await using UniPlusDbContext contexto = fixture.CreateDbContext();
        JulgamentoDeRecurso julgamento = await contexto.JulgamentosDeRecurso.AsNoTracking().Include(static aberto => aberto.Encaminhamentos)
            .SingleAsync(aberto => aberto.InscricaoId == recurso.InscricaoId);
        return julgamento.Encaminhamentos.Should().ContainSingle("o recurso não pode ficar sem banca").Subject;
    }

    private async Task ConsumirAsync(RecursoApresentado recurso)
    {
        UniPlusDbContext contexto = fixture.CreateDbContext();
        await using ConsumoDoRecursoApresentado consumo = await ConsumoDoRecursoApresentado.IniciarAsync(
            contexto, new JulgamentosDeRecursoRepository(contexto, fixture.Encryption, fixture.BlindIndex), new EnvelopeCodec());
        await consumo.ConsumirAsync(recurso);
        await consumo.ConfirmarAsync();
    }
}
