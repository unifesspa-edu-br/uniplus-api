namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Inscricoes;

using System.Text.Json;

using AwesomeAssertions;

using Microsoft.EntityFrameworkCore;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Application.DTOs;
using Unifesspa.UniPlus.Selecao.Application.DTOs.Comprovantes;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Records;
using Unifesspa.UniPlus.Selecao.IntegrationTests.TestSupport;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static Unifesspa.UniPlus.Selecao.IntegrationTests.Inscricoes.ProcessosDeInscricaoDeTeste;

[Trait("Category", "Integration")]
[Collection(InscricaoSobreProcessoPublicadoColecao.Nome)]
public sealed class RespostaOcultaNoSalvamentoDoRascunhoTests(InscricaoDbFixture fixture)
{
    private const string Controle = "PRECISA_ATENDIMENTO";
    private const string Campo = "RESPOSTA_OCULTA";
    private const string Outra = "OUTRA_RESPOSTA_OCULTA";
    private const string CampoDoGrupo = "RESPOSTA_OCULTA_MEMBRO";
    private const string Grupo = "COMPOSICAO_FAMILIAR";
    private readonly CenarioDeInscricaoPublicada _cenario = new(fixture);

    [Fact]
    public async Task Salvar_TextoEmSimOuNaoOculto_DescartaAResposta()
    {
        ProcessoSeletivo processo = Processo(nameof(Salvar_TextoEmSimOuNaoOculto_DescartaAResposta));
        await using UniPlusDbContext escrita = _cenario.CriarDbContext();
        (Guid processoId, InscricaoDto inicio) = await _cenario.PublicarEIniciarAsync(escrita, processo, PersonasDeTeste.FernandaDrumond);
        InscricaoRequest pedido = PedidoNoNivelSuperior();

        Result<InscricaoDto> resultado = await _cenario.SalvarAsync(escrita, processoId, pedido, inicio.ETag);

        resultado.IsSuccess.Should().BeTrue(resultado.Error?.Message);
        await using UniPlusDbContext leitura = _cenario.CriarDbContext();
        Inscricao inscricao = (await _cenario.NovoRepositorioDeInscricao(leitura).ObterPorIdAsync(inicio.Id))!;
        inscricao.Formulario.Preenchimento.Respostas.Should().ContainKey(Controle).And.NotContainKey(Campo);
    }

    [Fact]
    public async Task Salvar_TextoEmSimOuNaoOcultoNoGrupo_DescartaAResposta()
    {
        ProcessoSeletivo processo = Processo(nameof(Salvar_TextoEmSimOuNaoOcultoNoGrupo_DescartaAResposta));
        await using UniPlusDbContext escrita = _cenario.CriarDbContext();
        (Guid processoId, InscricaoDto inicio) = await _cenario.PublicarEIniciarAsync(escrita, processo, PersonasDeTeste.FernandaDrumond);
        InscricaoRequest pedido = PedidoNoGrupo();

        Result<InscricaoDto> resultado = await _cenario.SalvarAsync(escrita, processoId, pedido, inicio.ETag);

        resultado.IsSuccess.Should().BeTrue(resultado.Error?.Message);
        await using UniPlusDbContext leitura = _cenario.CriarDbContext();
        Inscricao inscricao = (await _cenario.NovoRepositorioDeInscricao(leitura).ObterPorIdAsync(inicio.Id))!;
        inscricao.Formulario.Preenchimento.Grupos[Grupo].Should().ContainSingle()
            .Which.Respostas.Should().NotContainKey(CampoDoGrupo);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Salvar_ValorAnteriorSubstituidoPorTextoOculto_RemoveValor(bool emGrupo)
    {
        ProcessoSeletivo processo = Processo(nameof(Salvar_ValorAnteriorSubstituidoPorTextoOculto_RemoveValor));
        await using UniPlusDbContext db = _cenario.CriarDbContext();
        (Guid processoId, InscricaoDto inicio) = await _cenario.PublicarEIniciarAsync(db, processo, PersonasDeTeste.FernandaDrumond);
        Result<InscricaoDto> anterior = await _cenario.SalvarAsync(db, processoId, PedidoComValorValido(emGrupo), inicio.ETag);
        anterior.IsSuccess.Should().BeTrue(anterior.Error?.Message);
        Result<InscricaoDto> salvo = await _cenario.SalvarAsync(db, processoId, emGrupo ? PedidoNoGrupo() : PedidoNoNivelSuperior(), anterior.Value!.ETag);
        salvo.IsSuccess.Should().BeTrue(salvo.Error?.Message);
        (Inscricao inscricao, _) = await _cenario.RelerAsync(processoId);
        RespostasDoCampo(inscricao, emGrupo).Should().NotContainKey(emGrupo ? CampoDoGrupo : Campo);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Enviar_RascunhoSalvoComTextoOculto_ConcluiSemResposta(bool emGrupo)
    {
        ProcessoSeletivo processo = Processo(nameof(Enviar_RascunhoSalvoComTextoOculto_ConcluiSemResposta));
        await using UniPlusDbContext db = _cenario.CriarDbContext();
        (Guid processoId, InscricaoDto inicio) = await _cenario.PublicarEIniciarAsync(db, processo, PersonasDeTeste.FernandaDrumond);
        InscricaoRequest pedido = PedidoParaEnvio(processo, emGrupo);
        Result<InscricaoDto> salvo = await _cenario.SalvarAsync(db, processoId, pedido, inicio.ETag);
        salvo.IsSuccess.Should().BeTrue(salvo.Error?.Message);
        ConferirRascunho(salvo.Value!, emGrupo);
        Result<ReciboDaInscricaoDto> resultado = await _cenario.EnviarAsync(db, processoId, PedidoDoRascunho(salvo.Value!), salvo.Value!.ETag, "00000999");
        resultado.IsSuccess.Should().BeTrue(resultado.Error?.Message);
        (Inscricao inscricao, IReadOnlyList<ComprovanteInscricao> comprovantes) = await _cenario.RelerAsync(processoId);
        RespostasDoCampo(inscricao, emGrupo).Should().NotContainKey(emGrupo ? CampoDoGrupo : Campo);
        await ConferirAusenciaNoBancoAsync(inicio.Id, emGrupo);
        ConferirComprovante(comprovantes, emGrupo);
    }

    private static InscricaoRequest PedidoDoRascunho(InscricaoDto salvo) => new(
        salvo.EscolhasDeCurso.OfertaCursoId, salvo.Formulario.Respostas, salvo.Formulario.Grupos, salvo.Formulario.Aceites,
        salvo.EscolhasDeCurso.OfertaCursoSegundaOpcaoId);

    private static void ConferirRascunho(InscricaoDto salvo, bool emGrupo)
    {
        if (emGrupo) salvo.Formulario.Grupos[Grupo].Single().Respostas.Should().NotContainKey(CampoDoGrupo);
        else salvo.Formulario.Respostas.Should().NotContainKey(Campo);
    }

    private async Task ConferirAusenciaNoBancoAsync(Guid id, bool emGrupo)
    {
        await using UniPlusDbContext db = _cenario.CriarDbContext();
        string codigo = emGrupo ? CampoDoGrupo : Campo;
        (await db.Set<RespostaDaInscricaoRecord>().AnyAsync(r => r.InscricaoId == id && r.DadoCodigo == codigo)).Should().BeFalse();
    }

    private static InscricaoRequest PedidoParaEnvio(ProcessoSeletivo processo, bool emGrupo)
    {
        InscricaoRequest pedido = CenarioDeInscricaoPublicada.PedidoDeEnvio(processo, PedidoNoNivelSuperior().Respostas!);
        if (!emGrupo) return pedido;
        Dictionary<string, IReadOnlyList<OcorrenciaDeGrupoInscricaoInput>> grupos = pedido.Grupos!.ToDictionary();
        OcorrenciaDeGrupoInscricaoInput membro = grupos[Grupo].Single();
        Dictionary<string, JsonElement> respostas = membro.Respostas!.ToDictionary();
        respostas[CampoDoGrupo] = JsonSerializer.SerializeToElement("texto inválido");
        grupos[Grupo] = [new(membro.Id, respostas)];
        return pedido with { Grupos = grupos };
    }

    private static void ConferirComprovante(IReadOnlyList<ComprovanteInscricao> comprovantes, bool emGrupo)
    {
        comprovantes.Should().ContainSingle();
        ComprovanteInscricao comprovante = comprovantes.Single();
        if (emGrupo) comprovante.Grupos[Grupo].Single().Respostas.Should().NotContainKey(CampoDoGrupo);
        else comprovante.TodasAsRespostas().Should().NotContainKey(Campo);
    }

    [Fact]
    public async Task Salvar_CifradaOcultaInvalida_RemoveValorEPreservaOutraCifra()
    {
        ProcessoSeletivo processo = Processo(nameof(Salvar_CifradaOcultaInvalida_RemoveValorEPreservaOutraCifra));
        await using UniPlusDbContext db = _cenario.CriarDbContext();
        (Guid processoId, InscricaoDto inicio) = await _cenario.PublicarEIniciarAsync(db, processo, PersonasDeTeste.FernandaDrumond);
        Result<InscricaoDto> anterior = await _cenario.SalvarAsync(db, processoId, PedidoCifrado(true), inicio.ETag);
        anterior.IsSuccess.Should().BeTrue(anterior.Error?.Message);
        Dictionary<string, byte[]> cifras = await CifrasAsync(inicio.Id);
        Result<InscricaoDto> salvo = await _cenario.SalvarAsync(db, processoId, PedidoCifrado(false), anterior.Value!.ETag);
        salvo.IsSuccess.Should().BeTrue(salvo.Error?.Message);
        Dictionary<string, byte[]> depois = await CifrasAsync(inicio.Id);
        cifras.Should().ContainKeys("OCULTO_CIFRADO", "OCULTO_CIFRADO_VALIDO");
        depois.Should().NotContainKey("OCULTO_CIFRADO");
        depois["OCULTO_CIFRADO_VALIDO"].Should().Equal(cifras["OCULTO_CIFRADO_VALIDO"]);
    }

    private static InscricaoRequest PedidoCifrado(bool visivel) => new(null, new Dictionary<string, JsonElement>
    {
        [Controle] = JsonSerializer.SerializeToElement(visivel),
        ["OCULTO_CIFRADO"] = JsonSerializer.SerializeToElement(visivel ? (object)true : "inválido"),
        ["OCULTO_CIFRADO_VALIDO"] = JsonSerializer.SerializeToElement(true),
    }, null, null);

    private async Task<Dictionary<string, byte[]>> CifrasAsync(Guid id)
    {
        await using UniPlusDbContext db = _cenario.CriarDbContext();
        List<RespostaDaInscricaoRecord> linhas = await db.Set<RespostaDaInscricaoRecord>().AsNoTracking()
            .Where(r => r.InscricaoId == id && (r.DadoCodigo == "OCULTO_CIFRADO" || r.DadoCodigo == "OCULTO_CIFRADO_VALIDO"))
            .ToListAsync();
        return linhas.ToDictionary(static r => r.DadoCodigo, static r => r.ValorCifrado!, StringComparer.Ordinal);
    }

    private static IReadOnlyDictionary<string, JsonElement> RespostasDoCampo(Inscricao inscricao, bool emGrupo) => emGrupo
        ? inscricao.Formulario.Preenchimento.Grupos[Grupo].Single().Respostas
        : inscricao.Formulario.Preenchimento.Respostas;

    private static InscricaoRequest PedidoComValorValido(bool emGrupo)
    {
        Dictionary<string, JsonElement> respostas = new() { [Controle] = JsonSerializer.SerializeToElement(true) };
        if (!emGrupo) respostas[Campo] = JsonSerializer.SerializeToElement(true);
        Dictionary<string, IReadOnlyList<OcorrenciaDeGrupoInscricaoInput>> grupos = new();
        if (emGrupo) grupos[Grupo] = [new("membro-1", new Dictionary<string, JsonElement> { [CampoDoGrupo] = JsonSerializer.SerializeToElement(true) })];
        return new(null, respostas, grupos, null);
    }

    internal static ProcessoSeletivo Processo(string nome)
    {
        DadoColetado controle = DadoColetadoDeTeste.Coletando(Controle, 1).Construir();
        DadoColetado campo = CampoOculto(Campo, 2);
        DadoColetado outra = CampoOculto(Outra, 3);
        DadoColetado cifrado = CampoCifrado("OCULTO_CIFRADO", 4);
        DadoColetado preservado = CampoCifrado("OCULTO_CIFRADO_VALIDO", 5);
        ProcessoSeletivo processo = NovoProcessoDeInscricao(nome, camposAdicionais: [controle, campo, outra, cifrado, preservado]);
        GrupoColetado original = processo.GruposColetados.Single();
        GrupoColetado grupo = GrupoColetadoDeTeste.Como(original)
            .NaOrdem(processo.DadosColetados.Max(static dado => dado.Ordem) + 1)
            .NoFormulario(processo.FormularioDe(PapelDoFormularioDeTeste.Inscricao))
            .ComCampos([.. original.Subitens, CampoOculto(CampoDoGrupo, 2)])
            .Construir();
        processo.DefinirItens([.. processo.DadosColetados.ForaDoConjuntoBasico()], grupos: [grupo]).IsSuccess.Should().BeTrue();
        return processo;
    }

    private static DadoColetado CampoCifrado(string codigo, int ordem) => DadoColetadoDeTeste.Coletando(codigo, ordem)
        .ComClassificacao("IDENTIFICADOR")
        .ExibidoQuando(ExibicaoDeTeste.Quando(Controle, Operador.Igual, true))
        .Construir();

    private static DadoColetado CampoOculto(string codigo, int ordem) => DadoColetadoDeTeste.Coletando(codigo, ordem)
        .ExibidoQuando(ExibicaoDeTeste.Quando(Controle, Operador.Igual, true))
        .Construir();

    private static InscricaoRequest PedidoNoNivelSuperior() => new(null, new Dictionary<string, JsonElement>
    {
        [Controle] = JsonSerializer.SerializeToElement(false),
        [Campo] = JsonSerializer.SerializeToElement("texto inválido"),
    }, null, null);

    private static InscricaoRequest PedidoNoGrupo() => new(null, new Dictionary<string, JsonElement>
    {
        [Controle] = JsonSerializer.SerializeToElement(false),
    }, new Dictionary<string, IReadOnlyList<OcorrenciaDeGrupoInscricaoInput>>
    {
        [Grupo] = [new OcorrenciaDeGrupoInscricaoInput("membro-1", new Dictionary<string, JsonElement>
        {
            [CampoDoGrupo] = JsonSerializer.SerializeToElement("texto inválido"),
        })],
    }, null);
}
