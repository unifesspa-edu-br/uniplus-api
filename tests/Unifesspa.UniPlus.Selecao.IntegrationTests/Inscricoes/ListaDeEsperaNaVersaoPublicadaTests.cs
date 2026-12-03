namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Inscricoes;

using System.Text.Json;

using AwesomeAssertions;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.DTOs;
using Unifesspa.UniPlus.Selecao.Application.DTOs.Comprovantes;
using Unifesspa.UniPlus.Selecao.Application.Services;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static CenarioDeInscricaoPublicada;
using static ProcessosDeInscricaoDeTeste;
using static PublicacaoDoProcessoDeTeste;

[Collection(InscricaoSobreProcessoPublicadoColecao.Nome)]
public sealed class ListaDeEsperaNaVersaoPublicadaTests(InscricaoDbFixture fixture)
{
    private readonly CenarioDeInscricaoPublicada _cenario = new(fixture);

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Publicar_DeclaracaoDaVersao_ApareceNaInscricao(bool indica)
    {
        ProcessoSeletivo processo = Processo(indica);
        await using UniPlusDbContext db = _cenario.CriarDbContext();
        (Guid id, InscricaoDto inicial) = await _cenario.PublicarEIniciarAsync(db, processo, PersonasDeTeste.FernandaDrumond);
        ContextoDaVersaoFixada contexto = await ContextoAsync(db, inicial.Formulario.VersaoFormularioId, id);

        contexto.Admitidas.OpcoesDeCurso.IndicaCursoDaListaDeEspera.Should().Be(indica);
        inicial.EscolhasDeCurso.IndicaCursoDaListaDeEspera.Should().Be(indica);
    }

    [Fact]
    public async Task SalvarEEnviar_EditalNaoPede_RecusaIndicacao()
    {
        ProcessoSeletivo processo = Processo(false);
        await using UniPlusDbContext db = _cenario.CriarDbContext();
        (Guid id, InscricaoDto inicial) = await _cenario.PublicarEIniciarAsync(db, processo, PersonasDeTeste.FernandaDrumond);
        InscricaoRequest pedido = PedidoDeEnvio(processo, new Dictionary<string, JsonElement>()) with
        { OfertaCursoListaDeEsperaId = processo.DistribuicaoVagas.Single().OfertaCursoOrigemId };

        Result<InscricaoDto> salvar = await _cenario.SalvarAsync(db, id, pedido, inicial.ETag);
        Result<ReciboDaInscricaoDto> enviar = await _cenario.EnviarAsync(db, id, pedido, inicial.ETag, "00000911");

        salvar.Errors.Should().Contain(e => e.Field == "ofertaCursoListaDeEsperaId" && e.Error.Code == InscricaoErrorCodes.ListaDeEsperaNaoPrevista);
        enviar.Errors.Should().Contain(e => e.Field == "ofertaCursoListaDeEsperaId" && e.Error.Code == InscricaoErrorCodes.ListaDeEsperaNaoPrevista);
    }

    [Fact]
    public async Task Retificar_DesligaPergunta_LeituraDoRascunhoDescartaEscolha()
    {
        ProcessoSeletivo anterior = Processo(true);
        ProcessoSeletivo nova = Processo(false);
        nova.DefinirDistribuicaoVagas([.. anterior.DistribuicaoVagas], DadosDeModalidadeDeTeste.DoCatalogo).IsSuccess.Should().BeTrue();
        (Guid id, DadosEdital dados, InscricaoDto salva) = await SalvarComIndicacaoAsync(anterior);
        await using (UniPlusDbContext db = _cenario.CriarDbContext()) await PublicarRetificacaoAsync(db, id, nova, dados);
        await using UniPlusDbContext leitura = _cenario.CriarDbContext();

        Result<InscricaoDto> resultado = await _cenario.ObterAsync(leitura, id, UsuarioComCpf(PersonasDeTeste.FernandaDrumond));

        resultado.Value!.Formulario.VersaoFormularioId.Should().NotBe(salva.Formulario.VersaoFormularioId);
        resultado.Value.EscolhasDeCurso.IndicaCursoDaListaDeEspera.Should().BeFalse();
        resultado.Value.EscolhasDeCurso.OfertaCursoListaDeEsperaId.Should().BeNull();
    }

    [Fact]
    public async Task Retificar_ComPerguntaEOUtraOferta_DescartaIndicacao()
    {
        ProcessoSeletivo anterior = Processo(true);
        ProcessoSeletivo nova = Processo(true);
        (Guid id, DadosEdital dados, InscricaoDto salva) = await SalvarComIndicacaoAsync(anterior);
        await using (UniPlusDbContext db = _cenario.CriarDbContext()) await PublicarRetificacaoAsync(db, id, nova, dados);
        await using UniPlusDbContext leitura = _cenario.CriarDbContext();

        Result<InscricaoDto> resultado = await _cenario.ObterAsync(leitura, id, UsuarioComCpf(PersonasDeTeste.FernandaDrumond));

        resultado.Value!.Formulario.VersaoFormularioId.Should().NotBe(salva.Formulario.VersaoFormularioId);
        resultado.Value.EscolhasDeCurso.IndicaCursoDaListaDeEspera.Should().BeTrue();
        resultado.Value.EscolhasDeCurso.OfertaCursoListaDeEsperaId.Should().BeNull();
    }

    [Fact]
    public async Task Retificar_InscricaoEnviada_ContinuaNaVersaoAnterior()
    {
        ProcessoSeletivo anterior = Processo(true);
        ProcessoSeletivo nova = Processo(false);
        nova.DefinirDistribuicaoVagas([.. anterior.DistribuicaoVagas], DadosDeModalidadeDeTeste.DoCatalogo).IsSuccess.Should().BeTrue();
        (Guid id, DadosEdital dados, InscricaoDto salva) = await SalvarComIndicacaoAsync(anterior);
        await EnviarAsync(id, anterior, salva.ETag);
        await using (UniPlusDbContext db = _cenario.CriarDbContext()) await PublicarRetificacaoAsync(db, id, nova, dados);
        await using UniPlusDbContext leitura = _cenario.CriarDbContext();

        Result<InscricaoDto> resultado = await _cenario.ObterAsync(leitura, id, UsuarioComCpf(PersonasDeTeste.FernandaDrumond));

        resultado.Value!.Formulario.VersaoFormularioId.Should().Be(salva.Formulario.VersaoFormularioId);
        resultado.Value.EscolhasDeCurso.OfertaCursoListaDeEsperaId.Should().Be(anterior.DistribuicaoVagas.Single().OfertaCursoOrigemId);
        resultado.Value.EscolhasDeCurso.IndicaCursoDaListaDeEspera.Should().BeTrue();
    }

    [Fact]
    public async Task CorrecaoPendente_RetiraIndicacao_EmiteNovoComprovante()
    {
        ProcessoSeletivo processo = Processo(true);
        (Guid id, _, InscricaoDto salva) = await SalvarComIndicacaoAsync(processo);
        await EnviarAsync(id, processo, salva.ETag);
        ReciboDaInscricaoDto enviadaNovamente = await CorrigirSemIndicacaoAsync(id, processo);

        (Inscricao atual, IReadOnlyList<ComprovanteInscricao> comprovantes) = await _cenario.RelerAsync(id);

        atual.Formulario.Preenchimento.Opcoes.ListaDeEspera.Should().BeNull();
        comprovantes.Should().HaveCount(2);
        comprovantes[0].OfertaCursoListaDeEsperaId.Should().Be(processo.DistribuicaoVagas.Single().OfertaCursoOrigemId);
        comprovantes[1].OfertaCursoListaDeEsperaId.Should().BeNull();
        enviadaNovamente.NumeroDoComprovante.Should().Be(2);
        await ConferirUltimoComprovanteAsync(atual.Id);
    }

    private async Task ConferirUltimoComprovanteAsync(Guid inscricaoId)
    {
        await using UniPlusDbContext db = _cenario.CriarDbContext();
        Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Repositories.ComprovanteDaInscricaoRepository repositorio = _cenario.NovoRepositorioDeComprovantes(db);
        (await repositorio.ObterComprovanteAsync(inscricaoId, 1))!.Vale.Should().BeFalse();
        (await repositorio.ObterComprovanteAsync(inscricaoId, 2))!.Vale.Should().BeTrue();
    }

    private async Task<ReciboDaInscricaoDto> CorrigirSemIndicacaoAsync(Guid id, ProcessoSeletivo processo)
    {
        (Inscricao enviada, _) = await _cenario.RelerAsync(id);
        InscricaoRequest pedido = PedidoDeEnvio(processo, new Dictionary<string, JsonElement>());
        await using UniPlusDbContext db = _cenario.CriarDbContext();
        Result<InscricaoDto> correcao = await _cenario.SalvarAsync(db, id, pedido, enviada.ETag);
        correcao.IsSuccess.Should().BeTrue(correcao.Error?.Message);
        Result<ReciboDaInscricaoDto> envio = await _cenario.EnviarAsync(db, id, pedido, correcao.Value!.ETag, "00000912");
        envio.IsSuccess.Should().BeTrue(envio.Error?.Message);
        return envio.Value!;
    }

    private async Task EnviarAsync(Guid id, ProcessoSeletivo processo, string etag)
    {
        Guid oferta = processo.DistribuicaoVagas.Single().OfertaCursoOrigemId;
        InscricaoRequest pedido = PedidoDeEnvio(processo, new Dictionary<string, JsonElement>()) with { OfertaCursoListaDeEsperaId = oferta };
        await using UniPlusDbContext db = _cenario.CriarDbContext();
        Result<ReciboDaInscricaoDto> envio = await _cenario.EnviarAsync(db, id, pedido, etag, "00000910");
        envio.IsSuccess.Should().BeTrue(envio.Error?.Message);
    }

    private async Task<(Guid Id, DadosEdital Dados, InscricaoDto Salva)> SalvarComIndicacaoAsync(ProcessoSeletivo processo)
    {
        await using UniPlusDbContext db = _cenario.CriarDbContext();
        (Guid id, DadosEdital dados) = await PublicarEDivulgarAsync(db, processo);
        string etag = await _cenario.IniciarComoFernandaAsync(db, id);
        Guid oferta = processo.DistribuicaoVagas.Single().OfertaCursoOrigemId;
        Result<InscricaoDto> salva = await _cenario.SalvarAsync(db, id, new InscricaoRequest(OfertaCursoId: oferta, OfertaCursoListaDeEsperaId: oferta), etag);
        salva.IsSuccess.Should().BeTrue(salva.Error?.Message);
        return (id, dados, salva.Value!);
    }

    private static ProcessoSeletivo Processo(bool indica)
    {
        ProcessoSeletivo processo = NovoProcessoDeInscricao("Processo fictício de lista de espera");
        processo.DefinirOpcoesDeCurso(new(1, indica)).IsSuccess.Should().BeTrue();
        return processo;
    }
}
