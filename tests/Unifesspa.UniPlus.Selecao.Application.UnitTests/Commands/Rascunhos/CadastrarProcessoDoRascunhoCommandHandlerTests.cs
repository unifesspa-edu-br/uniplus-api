namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands.Rascunhos;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Configuracao.Contracts;
using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Commands.Rascunhos;
using Unifesspa.UniPlus.Selecao.Application.Services;
using Unifesspa.UniPlus.Selecao.Application.Services.Rascunhos;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.TestSupport;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.MotivosDeDecisao;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

public sealed class CadastrarProcessoDoRascunhoCommandHandlerTests
{
    private readonly CenarioDoRascunho _cenario = new();
    private readonly IMotivoDeDecisaoDoProcessoRepository _motivos = Substitute.For<IMotivoDeDecisaoDoProcessoRepository>();

    public CadastrarProcessoDoRascunhoCommandHandlerTests()
    {
        _cenario.GeoConhece("1504208", "Marabá");
        _cenario.Tipos.ObterAtivoPorCodigoAsync("SISU", Arg.Any<CancellationToken>())
            .Returns(new TipoProcessoView(Guid.CreateVersion7(), "SISU", "Seleção", null));
    }

    private Task<Result> Cadastrar(Guid id, PrecondicaoIfMatch precondicao)
    {
        ConfiguracaoDoRascunhoAPublicar configuracao = new(_cenario.Leitura, _cenario.UnidadesDoDocumento);
        RegistroDoProcessoDoRascunho registro = new(_cenario.Processos, _motivos, _cenario.Rascunhos);
        CadastroDoProcessoDoRascunho cadastro = new(configuracao, _cenario.Processos, registro, _cenario.UnitOfWork);
        return CadastrarProcessoDoRascunhoCommandHandler.Handle(new(id, precondicao), _cenario.Bloqueio,
            new LeituraDoInstanteDoComando(_cenario.Relogio, new ResolvedorFusoDeTeste()), cadastro, CancellationToken.None);
    }

    private static string Documento(string nome = "Seleção", string identificador = "selecao-teste") => $$"""
        { "identificacao": { "nome": "{{nome}}", "tipoProcessoCodigo": "SISU", "unidadeAdministradoraCodigo": "CEPS",
          "origemCandidatos": "IMPORTACAO_EXTERNA", "localidadeCodigoIbge": "1504208", "identificadorLegivel": "{{identificador}}" } }
        """;

    [Fact]
    public async Task Handle_ImportacaoComDeclaracoesAusentes_RecusaCadaCampo()
    {
        DocumentoComDeclaracoesAusentes.Configurar(_cenario);
        RascunhoDeProcessoSeletivo rascunho = _cenario.ExisteUmRascunhoNaRevisao1(CenarioDoRascunho.Ceps, DocumentoComDeclaracoesAusentes.Conteudo);
        Result resultado = await Cadastrar(rascunho.Id, CenarioDoRascunho.Precondicao(rascunho));

        resultado.IsFailure.Should().BeTrue();
        resultado.Errors.Select(e => (e.Field, e.Error.Code)).Should().Contain([
            ("/cronograma/fases/0/bancasRequeridas/0/modalidadesDaConvocacao", "Banca.ModalidadeDaConvocacaoObrigatoria"),
            ("/cronograma/fases/0/bancasRequeridas/1/modalidadesDaConvocacao", "Banca.ModalidadeDaConvocacaoObrigatoria"),
            ("/etapas/0/condicaoDoPublico", "Etapa.CondicaoDoPublicoObrigatoria")]);
        await NadaGravado();
    }

    [Fact]
    public async Task Handle_PrecondicaoAusente_RecusaAntesDaTrava()
    {
        Result resultado = await Cadastrar(Guid.CreateVersion7(), PrecondicaoIfMatch.Ausente);
        resultado.Error!.Code.Should().Be(PrecondicaoErrorCodes.Requerida);
        await _cenario.Rascunhos.DidNotReceiveWithAnyArgs().ObterParaMutacaoAsync(default, default);
    }

    [Theory]
    [InlineData(null, ProcessoSeletivoErrorCodes.NaoEncontrado)]
    [InlineData(false, RascunhoDeProcessoSeletivoErrorCodes.JaCadastrado)]
    [InlineData(true, RascunhoDeProcessoSeletivoErrorCodes.JaPublicado)]
    public async Task Handle_LinhaAusente_RecusaConformeEstado(bool? publicado, string codigo)
    {
        Guid id = Guid.CreateVersion7();
        if (publicado.HasValue) _cenario.Processos.ObterEstadoAsync(id, Arg.Any<CancellationToken>())
            .Returns(new EstadoDoProcesso(Guid.Empty, SituacaoDoProcessoSeletivo.Rascunho, publicado.Value));
        Result resultado = await Cadastrar(id, PrecondicaoIfMatch.DeTags(["\"1\""]));
        resultado.Error!.Code.Should().Be(codigo);
        await NadaGravado();
    }

    [Fact]
    public async Task Handle_SemPermissao_RecusaAntesDaRevisao()
    {
        RascunhoDeProcessoSeletivo rascunho = _cenario.ExisteUmRascunhoNaRevisao1(CenarioDoRascunho.Ceps);
        _cenario.NaoPodeConfigurarEm(CenarioDoRascunho.Ceps);
        Result resultado = await Cadastrar(rascunho.Id, PrecondicaoIfMatch.DeTags(["\"7\""]));
        resultado.Error!.Code.Should().Be(ProcessoSeletivoErrorCodes.NaoEncontrado);
        await NadaGravado();
    }

    [Fact]
    public async Task Handle_RevisaoObsoleta_Recusa()
    {
        RascunhoDeProcessoSeletivo rascunho = _cenario.ExisteUmRascunhoNaRevisao1(CenarioDoRascunho.Ceps);
        Result resultado = await Cadastrar(rascunho.Id, PrecondicaoIfMatch.DeTags(["\"7\""]));
        resultado.Error!.Code.Should().Be(PrecondicaoErrorCodes.Falhou);
        await NadaGravado();
    }

    [Fact]
    public async Task Handle_DocumentoInvalido_NaoRegistra()
    {
        RascunhoDeProcessoSeletivo rascunho = _cenario.ExisteUmRascunhoNaRevisao1(CenarioDoRascunho.Ceps);
        Result resultado = await Cadastrar(rascunho.Id, CenarioDoRascunho.Precondicao(rascunho));
        resultado.IsFailure.Should().BeTrue();
        await NadaGravado();
    }

    [Fact]
    public async Task Handle_DocumentoValido_GravaProcessoERemoveRascunho()
    {
        RascunhoDeProcessoSeletivo rascunho = _cenario.ExisteUmRascunhoNaRevisao1(CenarioDoRascunho.Ceps, Documento());
        Result resultado = await Cadastrar(rascunho.Id, CenarioDoRascunho.Precondicao(rascunho));
        resultado.IsSuccess.Should().BeTrue();
        await _cenario.Processos.Received(1).AdicionarAsync(Arg.Is<ProcessoSeletivo>(p => p.Id == rascunho.Id), Arg.Any<CancellationToken>());
        _cenario.Rascunhos.Received(1).Remover(rascunho);
        await _cenario.UnitOfWork.Received(1).SalvarAlteracoesAsync(Arg.Any<CancellationToken>());
        await _cenario.Documentos.DidNotReceiveWithAnyArgs().RemoverDoProcessoAsync(default, default);
    }

    [Fact]
    public async Task Handle_DocumentoComMotivo_GravaProcessoEMotivoERemoveRascunho()
    {
        MotivoDeDecisao motivo = MotivoDeDecisao.Criar(new CamposDoMotivo("ISENCAO_DA_TAXA", "RENDA", "Descrição de teste", FundamentoIsencao.CadastroUnico.Codigo(), SentidoDoMotivo.Favoravel)).Value!;
        _cenario.Motivos.ListarPorCodigosAsync(default!, default).ReturnsForAnyArgs([motivo]);
        _cenario.TiposFase.ListarVivasPorCodigosAsync(default!, default).ReturnsForAnyArgs(
            [new TipoFaseView(Guid.CreateVersion7(), "INSCRICAO", "Inscrição", null, false, false, null, true, false, false, "NO_EDITAL")]);
        string documento = Documento()[..^1] + """, "cronograma": {"fases": [{"chave": "inscricao", "tipoFaseCodigo": "INSCRICAO", "inicio": "2027-01-10T03:00:00Z", "fim": "2027-01-20T03:00:00Z"}]}, "motivosDeDecisao": [{"faseChave": "inscricao", "tipoDeDecisaoCodigo": "ISENCAO_DA_TAXA", "codigo": "RENDA"}]}""";
        RascunhoDeProcessoSeletivo rascunho = _cenario.ExisteUmRascunhoNaRevisao1(CenarioDoRascunho.Ceps, documento);
        Result resultado = await Cadastrar(rascunho.Id, CenarioDoRascunho.Precondicao(rascunho));
        resultado.IsSuccess.Should().BeTrue(string.Join(", ", resultado.Errors.Select(e => $"{e.Field}: {e.Error.Code}")));
        await _cenario.Processos.Received(1).AdicionarAsync(Arg.Is<ProcessoSeletivo>(p => p.Id == rascunho.Id), Arg.Any<CancellationToken>());
        await _motivos.Received(1).AdicionarAsync(Arg.Is<MotivoDeDecisaoDoProcesso>(m => m.ProcessoSeletivoId == rascunho.Id && m.MotivoDeDecisaoOrigemId == motivo.Id), Arg.Any<CancellationToken>());
        _cenario.Rascunhos.Received(1).Remover(rascunho);
        await _cenario.UnitOfWork.Received(1).SalvarAlteracoesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_MotivoDesativado_RecusaSemRegistrar()
    {
        MotivoDeDecisao motivo = MotivoDeDecisao.Criar(new CamposDoMotivo("ISENCAO_DA_TAXA", "RENDA", "Descrição de teste", FundamentoIsencao.CadastroUnico.Codigo(), SentidoDoMotivo.Favoravel)).Value!;
        motivo.Desativar().IsSuccess.Should().BeTrue();
        _cenario.Motivos.ListarPorCodigosAsync(default!, default).ReturnsForAnyArgs([motivo]);
        _cenario.TiposFase.ListarVivasPorCodigosAsync(default!, default).ReturnsForAnyArgs(
            [new TipoFaseView(Guid.CreateVersion7(), "INSCRICAO", "Inscrição", null, false, false, null, true, false, false, "NO_EDITAL")]);
        string documento = Documento()[..^1] + """, "cronograma": {"fases": [{"chave": "inscricao", "tipoFaseCodigo": "INSCRICAO", "inicio": "2027-01-10T03:00:00Z", "fim": "2027-01-20T03:00:00Z"}]}, "motivosDeDecisao": [{"faseChave": "inscricao", "tipoDeDecisaoCodigo": "ISENCAO_DA_TAXA", "codigo": "RENDA"}]}""";
        RascunhoDeProcessoSeletivo rascunho = _cenario.ExisteUmRascunhoNaRevisao1(CenarioDoRascunho.Ceps, documento);
        Result resultado = await Cadastrar(rascunho.Id, CenarioDoRascunho.Precondicao(rascunho));
        resultado.IsFailure.Should().BeTrue();
        resultado.Errors.Should().ContainSingle(e => e.Field == "/motivosDeDecisao/0" && e.Error.Code == MotivoDeDecisaoErrorCodes.MotivoDesativado);
        await NadaGravado();
    }

    [Fact]
    public async Task Handle_IdentificadorEmUsoEAusenciaDeNome_AcrescentaUsoPorUltimo()
    {
        _cenario.Processos.IdentificadorLegivelEmUsoAsync(default!, default, default).ReturnsForAnyArgs(true);
        RascunhoDeProcessoSeletivo rascunho = _cenario.ExisteUmRascunhoNaRevisao1(CenarioDoRascunho.Ceps, Documento(" "));
        Result resultado = await Cadastrar(rascunho.Id, CenarioDoRascunho.Precondicao(rascunho));
        resultado.Errors[0].Error.Code.Should().Be(ProcessoSeletivoErrorCodes.NomeAusente);
        resultado.Errors[^1].Error.Code.Should().Be(ProcessoSeletivoErrorCodes.IdentificadorLegivelEmUso);
        await NadaGravado();
    }

    [Fact]
    public async Task Handle_IdentificadorEmUso_RecusaSemOutrasCausas()
    {
        _cenario.Processos.IdentificadorLegivelEmUsoAsync(default!, default, default).ReturnsForAnyArgs(true);
        RascunhoDeProcessoSeletivo rascunho = _cenario.ExisteUmRascunhoNaRevisao1(CenarioDoRascunho.Ceps, Documento());
        Result resultado = await Cadastrar(rascunho.Id, CenarioDoRascunho.Precondicao(rascunho));
        resultado.Errors.Should().ContainSingle(erro => erro.Error.Code == ProcessoSeletivoErrorCodes.IdentificadorLegivelEmUso);
        await NadaGravado();
    }

    [Fact]
    public async Task Handle_IdentificadorInvalido_NaoConsultaUso()
    {
        RascunhoDeProcessoSeletivo rascunho = _cenario.ExisteUmRascunhoNaRevisao1(CenarioDoRascunho.Ceps, Documento(identificador: " "));
        Result resultado = await Cadastrar(rascunho.Id, CenarioDoRascunho.Precondicao(rascunho));
        resultado.IsFailure.Should().BeTrue();
        await _cenario.Processos.DidNotReceiveWithAnyArgs().IdentificadorLegivelEmUsoAsync(default!, default, default);
        await NadaGravado();
    }

    private async Task NadaGravado()
    {
        await _cenario.Processos.DidNotReceiveWithAnyArgs().AdicionarAsync(default!, default);
        await _motivos.DidNotReceiveWithAnyArgs().AdicionarAsync(default!, default);
        _cenario.Rascunhos.DidNotReceiveWithAnyArgs().Remover(default!);
        await _cenario.UnitOfWork.DidNotReceiveWithAnyArgs().SalvarAlteracoesAsync(default);
    }
}
