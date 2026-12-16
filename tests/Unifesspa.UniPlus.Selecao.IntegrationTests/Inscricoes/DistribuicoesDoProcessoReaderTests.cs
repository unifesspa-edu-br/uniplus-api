namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Inscricoes;

using AwesomeAssertions;

using Microsoft.EntityFrameworkCore;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Readers;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Records;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Repositories;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static Unifesspa.UniPlus.Selecao.IntegrationTests.Inscricoes.CenarioDaInscricaoGravada;

[Collection(InscricaoSobreProcessoPublicadoColecao.Nome)]
public sealed class DistribuicoesDoProcessoReaderTests(InscricaoDbFixture fixture)
{
    private static readonly DateTimeOffset Instante = new(2026, 10, 10, 12, 0, 0, TimeSpan.Zero);
    private readonly CenarioDaInscricaoGravada _cenario = new(fixture);

    [Fact]
    public async Task LerAsync_SemInscricoes_RetornaContagensVazias()
    {
        ContagensDasDistribuicoes resultado = await LerAsync(Guid.CreateVersion7());
        resultado.TotalDeInscricoesEnviadas.Should().Be(0);
        resultado.Opcoes.Should().BeEmpty();
    }

    [Fact]
    public async Task LerAsync_ReenvioComDuasOpcoes_ConsideraSomenteUltimoComprovante()
    {
        Guid processo = Guid.CreateVersion7();
        Guid segunda = Guid.CreateVersion7();
        Inscricao inscricao = NovaInscricao(PersonasDeTeste.FernandaDrumond, processo);
        ComprovanteInscricao anterior = Enviar(inscricao, "000901", Envio(segunda, Instante, [new("ANTIGA", "Antiga", 0)])).Value!;
        ComprovanteInscricao atual = Enviar(inscricao, "000901", Envio(segunda, Instante.AddMinutes(1),
            [new("AC", "Ampla concorrência", 0), new("EP", "Escola pública", 1)])).Value!;
        await _cenario.GravarAsync(inscricao, atual, anterior);
        ContagensDasDistribuicoes resultado = await LerAsync(processo);
        resultado.TotalDeInscricoesEnviadas.Should().Be(1);
        resultado.Opcoes.Should().HaveCount(2);
        ConferirOpcao(resultado, OfertaDoProcesso, 1, ["AC", "EP"]);
        ConferirOpcao(resultado, segunda, 2, ["AC"]);
    }

    [Fact]
    public async Task LerAsync_ModalidadeSemCodigo_LancaExcecao()
    {
        Guid processo = Guid.CreateVersion7();
        Inscricao inscricao = NovaInscricao(PersonasDeTeste.FernandaDrumond, processo);
        ComprovanteInscricao comprovante = Enviar(inscricao, "000906", Envio(Guid.CreateVersion7(), Instante,
            [new("AC", "Ampla concorrência", 0)])).Value!;
        await _cenario.GravarAsync(inscricao, comprovante);
        await RetirarCodigoDaModalidadeAsync(comprovante.Id);

        await ((Func<Task>)(() => LerAsync(processo))).Should().ThrowAsync<InvalidOperationException>()
            .WithMessage($"Modalidade inválida para a oferta {OfertaDoProcesso}, ordem 1.");
    }

    [Fact]
    public async Task LerAsync_ModalidadeComCodigoESemNome_LancaExcecao()
    {
        Guid processo = Guid.CreateVersion7();
        Inscricao inscricao = NovaInscricao(PersonasDeTeste.FernandaDrumond, processo);
        ComprovanteInscricao comprovante = Enviar(inscricao, "000909", Envio(Guid.CreateVersion7(), Instante,
            [new("AC", "Ampla concorrência", 0)])).Value!;
        await _cenario.GravarAsync(inscricao, comprovante);
        await RetirarNomeDaModalidadeAsync(comprovante.Id);

        await ((Func<Task>)(() => LerAsync(processo))).Should().ThrowAsync<InvalidOperationException>()
            .WithMessage($"Modalidade inválida para a oferta {OfertaDoProcesso}, ordem 1.");
    }

    [Fact]
    public async Task LerAsync_MesmaModalidadeComNomePresenteEAusente_LancaExcecao()
    {
        Guid processo = Guid.CreateVersion7();
        Inscricao primeira = NovaInscricao(PersonasDeTeste.FernandaDrumond, processo);
        Inscricao segunda = NovaInscricao(PersonasDeTeste.KevinCarvalho, processo);
        ConteudoDoEnvio envio = Envio(Guid.CreateVersion7(), Instante, [new("AC", "Ampla concorrência", 0)]);
        ComprovanteInscricao valido = Enviar(primeira, "000910", envio).Value!;
        ComprovanteInscricao semNome = Enviar(segunda, "000911", envio).Value!;
        await _cenario.GravarAsync(primeira, valido);
        await _cenario.GravarAsync(segunda, semNome);
        await RetirarNomeDaModalidadeAsync(semNome.Id);
        await ((Func<Task>)(() => LerAsync(processo))).Should().ThrowAsync<InvalidOperationException>()
            .WithMessage($"Modalidade inválida para a oferta {OfertaDoProcesso}, ordem 1.");
    }

    [Fact]
    public async Task LerAsync_ComprovantesNoMesmoInstante_UsaMaiorId()
    {
        Guid processo = Guid.CreateVersion7();
        Guid segunda = Guid.CreateVersion7();
        Inscricao inscricao = NovaInscricao(PersonasDeTeste.FernandaDrumond, processo);
        ComprovanteInscricao primeiro = Enviar(inscricao, "000907", Envio(segunda, Instante, [new("A", "A", 0)])).Value!;
        ComprovanteInscricao segundo = Enviar(inscricao, "000907", Envio(segunda, Instante, [new("B", "B", 0)])).Value!;
        await _cenario.GravarAsync(inscricao, primeiro, segundo);

        ContagensDasDistribuicoes resultado = await LerAsync(processo);

        ConferirOpcao(resultado, OfertaDoProcesso, 1, [primeiro.Id.CompareTo(segundo.Id) > 0 ? "A" : "B"]);
    }

    [Fact]
    public async Task LerAsync_ModalidadeRepetidaNoComprovante_ContaUmaVez()
    {
        Guid processo = Guid.CreateVersion7();
        Inscricao inscricao = NovaInscricao(PersonasDeTeste.FernandaDrumond, processo);
        ComprovanteInscricao comprovante = Enviar(inscricao, "000908", Envio(Guid.CreateVersion7(), Instante,
            [new("AC", "Ampla concorrência", 0), new("AC", "Ampla concorrência", 0)])).Value!;
        await _cenario.GravarAsync(inscricao, comprovante);

        ContagensDasDistribuicoes resultado = await LerAsync(processo);

        ConferirOpcao(resultado, OfertaDoProcesso, 1, ["AC"]);
    }

    [Fact]
    public async Task LerAsync_SemModalidadeECanceladaERascunho_ContaSomenteEnviadas()
    {
        Guid processo = Guid.CreateVersion7();
        Inscricao enviada = NovaInscricao(PersonasDeTeste.FernandaDrumond, processo);
        ComprovanteInscricao comprovante = Enviar(enviada, "000902").Value!;
        await _cenario.GravarAsync(enviada, comprovante);
        await GravarCanceladaERascunhoAsync(processo);
        ContagensDasDistribuicoes resultado = await LerAsync(processo);
        resultado.TotalDeInscricoesEnviadas.Should().Be(1);
        ContagemDaOpcaoDaOferta opcao = resultado.Opcoes.Should().ContainSingle().Subject;
        (opcao.OfertaCursoId, opcao.Ordem, opcao.Inscricoes, opcao.SemModalidadeApurada).Should().Be((OfertaDoProcesso, 1, 1L, 1L));
        opcao.Modalidades.Should().BeEmpty();
    }

    [Fact]
    public async Task LerAsync_CorrecaoPendente_MantemAsOpcoesDoEnvio()
    {
        Guid processo = Guid.CreateVersion7();
        Inscricao inscricao = NovaInscricao(PersonasDeTeste.FernandaDrumond, processo);
        ComprovanteInscricao comprovante = Enviar(inscricao, "000904").Value!;
        await _cenario.GravarAsync(inscricao, comprovante);
        await GravarCorrecaoAsync(inscricao);
        ContagensDasDistribuicoes resultado = await LerAsync(processo);
        resultado.TotalDeInscricoesEnviadas.Should().Be(1);
        resultado.Opcoes.Should().ContainSingle().Which.OfertaCursoId.Should().Be(OfertaDoProcesso);
    }

    [Fact]
    public async Task LerAsync_EnviadaSemComprovante_ContaNoTotal()
    {
        Guid processo = Guid.CreateVersion7();
        Inscricao inscricao = NovaInscricao(PersonasDeTeste.FernandaDrumond, processo);
        Enviar(inscricao, "000905").IsSuccess.Should().BeTrue();
        await _cenario.GravarAsync(inscricao);
        ContagensDasDistribuicoes resultado = await LerAsync(processo);
        resultado.TotalDeInscricoesEnviadas.Should().Be(1);
        resultado.Opcoes.Should().BeEmpty();
    }

    private async Task RetirarCodigoDaModalidadeAsync(Guid comprovanteId)
    {
        await using UniPlusDbContext contexto = _cenario.CriarDbContext();
        await contexto.Database.ExecuteSqlInterpolatedAsync($"""
            UPDATE selecao.comprovantes_inscricao
            SET modalidades = jsonb_build_array((modalidades->0) - 'Codigo')
            WHERE id = {comprovanteId}
            """);
    }

    private async Task RetirarNomeDaModalidadeAsync(Guid comprovanteId)
    {
        await using UniPlusDbContext contexto = _cenario.CriarDbContext();
        await contexto.Database.ExecuteSqlInterpolatedAsync($"""
            UPDATE selecao.comprovantes_inscricao
            SET modalidades = jsonb_build_array((modalidades->0) - 'Nome')
            WHERE id = {comprovanteId}
            """);
    }

    private async Task GravarCorrecaoAsync(Inscricao inscricao)
    {
        await using UniPlusDbContext contexto = _cenario.CriarDbContext();
        await MarcarPreenchimentoEnviadoAsync(contexto, inscricao.Id);
        CorrecaoPendenteRepository repositorio = new(contexto, _cenario.Encryption, TimeProvider.System);
        CorrecoesDaInscricao correcoes = await repositorio.ObterDaInscricaoAsync(inscricao.Id);
        FormularioDaInscricao formulario = inscricao.Formulario;
        PreenchimentoDoCandidato preenchimento = formulario.Preenchimento.ComOpcoes(
            OpcoesDeCursoDaInscricao.Reidratar(Guid.CreateVersion7(), null));
        FormularioDaInscricao alterado = FormularioDaInscricao.Reidratar(formulario.VersaoFormularioId, preenchimento,
            formulario.Derivados, formulario.DefinicoesDasRespostas, formulario.FormulariosDasRespostas);
        correcoes.DoFormulario(formulario.FormulariosDasRespostas.FormularioDoDado("CPF")!, alterado);
        await repositorio.GravarAsync(correcoes);
        await contexto.SaveChangesAsync();
    }

    private static async Task MarcarPreenchimentoEnviadoAsync(UniPlusDbContext contexto, Guid inscricaoId)
    {
        PreenchimentoDoFormularioRecord preenchimento = await contexto.PreenchimentosDoFormulario.SingleAsync(p => p.InscricaoId == inscricaoId);
        preenchimento.Situacao = SituacaoDoPreenchimento.Enviado;
        preenchimento.EnviadoEm = preenchimento.CreatedAt;
        await contexto.SaveChangesAsync();
    }

    private async Task GravarCanceladaERascunhoAsync(Guid processo)
    {
        Inscricao cancelada = NovaInscricao(PersonasDeTeste.KevinCarvalho, processo);
        ComprovanteInscricao comprovante = Enviar(cancelada, "000903", new ConteudoDoEnvio { Instante = Instante }).Value!;
        await _cenario.GravarAsync(cancelada, comprovante);
        await _cenario.CancelarAsync(cancelada.Id, null, Instante.AddMinutes(1));
        Inscricao rascunho = NovaInscricao(PersonasDeTeste.ErickIsaacRamos, processo);
        await _cenario.GravarAsync(rascunho);
    }

    private static ConteudoDoEnvio Envio(Guid segunda, DateTimeOffset instante, ModalidadeDeConcorrencia[] modalidades) => new()
    {
        Instante = instante,
        SegundaOfertaDeCurso = segunda,
        Admitidas = Admitidas with { OfertasDeCurso = new HashSet<Guid> { OfertaDoProcesso, segunda }, OpcoesDeCurso = new(2, false) },
        Avaliacao = FormularioDeTeste.AvaliacaoSemOcultos with
        {
            Modalidades = Concorrencia(modalidades),
            ModalidadesSegundaOpcao = Concorrencia([new("AC", "Ampla concorrência", 0)]),
        },
    };

    private static ModalidadesDeConcorrencia Concorrencia(ModalidadeDeConcorrencia[] modalidades) =>
        new(SituacaoDasModalidades.Concorre, modalidades, [], new DependenciasDaAvaliacao([], []));

    private static void ConferirOpcao(ContagensDasDistribuicoes resultado, Guid oferta, int ordem, string[] codigos)
    {
        ContagemDaOpcaoDaOferta opcao = resultado.Opcoes.Single(o => o.OfertaCursoId == oferta && o.Ordem == ordem);
        opcao.Inscricoes.Should().Be(1);
        opcao.SemModalidadeApurada.Should().Be(0);
        opcao.Modalidades.Select(static m => m.Codigo).Should().Equal(codigos);
        opcao.Modalidades.Should().AllSatisfy(static m => m.Inscricoes.Should().Be(1));
    }

    private async Task<ContagensDasDistribuicoes> LerAsync(Guid processo)
    {
        await using UniPlusDbContext contexto = _cenario.CriarDbContext();
        return await new DistribuicoesDoProcessoReader(contexto).LerAsync(processo);
    }
}
