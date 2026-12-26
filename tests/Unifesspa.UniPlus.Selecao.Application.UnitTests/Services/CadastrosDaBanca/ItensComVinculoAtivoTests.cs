namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.CadastrosDaBanca;

using System.Text.Json;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Domain.Enums;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Application.DTOs.CadastrosDaBanca;
using Unifesspa.UniPlus.Selecao.Application.Services.CadastrosDaBanca;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.DadosDaEtapa;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas.AnaliseDosDocumentos;
using Unifesspa.UniPlus.Selecao.Domain.Services;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static Unifesspa.UniPlus.Testes.Compartilhado.ExigenciaDaEtapaDeTeste;

/// <summary>
/// O documento exigido só de quem tem vínculo ativo de graduação, na consulta do cadastro e no parecer: a banca lê a resposta que o
/// comprovante do envio guardou, a mesma que o formulário da pessoa usou.
/// </summary>
public sealed class ItensComVinculoAtivoTests
{
    private static readonly MotivoDoParecer Favoravel = new(Guid.CreateVersion7(), SentidoDoMotivo.Favoravel);
    private static readonly MotivoDoParecer Desfavoravel = new(Guid.CreateVersion7(), SentidoDoMotivo.Desfavoravel);

    private readonly CenarioDosDocumentosDoCadastro _cenario = new();
    private readonly RegraDeComprovacao _deTodos;
    private readonly RegraDeComprovacao _doVinculo;

    public ItensComVinculoAtivoTests()
    {
        _deTodos = Exigir(_cenario.Etapa.Id, ClassificacaoDeProtecao.Pessoal);
        _doVinculo = Exigir(_cenario.Etapa.Id, ClassificacaoDeProtecao.Pessoal, (ExigenciasDoVinculoAtivo.CodigoDoDado, true));
    }

    [Fact(DisplayName = "De quem não tem vínculo o documento não aparece, e o parecer defere sem ele")]
    public async Task SemVinculo_NaoAparece()
    {
        ItensDoCadastro obtido = await ListarAsync(possuiVinculo: false);

        obtido.Itens.Should().ContainSingle().Which.Exigencia.Id.Should().Be(_deTodos.DocumentoExigido!.Id);
        Parecer(obtido, naoAceitar: null).Value!.Deferida.Should().BeTrue();
    }

    [Fact(DisplayName = "De quem tem vínculo o documento é exigido: sem arquivo não pode ser aceito, e não aceito indefere")]
    public async Task ComVinculo_Exigido()
    {
        ItensDoCadastro obtido = await ListarAsync(possuiVinculo: true);

        ItemDoCadastroDto item = DoVinculo(obtido);
        (item.Obrigatoria, item.Indefinida, item.Dispensada, item.VinculoNaoVerificado).Should().Be((true, false, false, false));
        Parecer(obtido, naoAceitar: null).Errors.Should().Contain(static recusa => recusa.Error.Code == ParecerDaBancaErrorCodes.AceiteSemDocumento);
        Parecer(obtido, naoAceitar: item.ItemId).Value!.Deferida.Should().BeFalse();
    }

    [Fact(DisplayName = "De quem tem vínculo e enviou o documento, o parecer com tudo aceito defere")]
    public async Task ComVinculo_Entregue()
    {
        ItensDoCadastro obtido = await ListarAsync(possuiVinculo: true, entregarODoVinculo: true);

        DoVinculo(obtido).Situacao.Codigo.Should().Be("ENTREGUE");
        Parecer(obtido, naoAceitar: null).Value!.Deferida.Should().BeTrue();
    }

    [Fact(DisplayName = "Com dois formulários, cada documento segue a resposta registrada no envio do formulário dele")]
    public async Task FormulariosComRespostasDiferentes_CadaDocumentoSegueSeuEnvio()
    {
        CondicaoGatilho condicao = CondicaoGatilho.Criar(0, ExigenciasDoVinculoAtivo.CodigoDoDado, Operador.Igual, JsonSerializer.SerializeToElement(true)).Value!;
        DocumentoExigido segundo = DocumentoExigidoDeTeste.Novo().NaEtapa(_cenario.Etapa.Id).NoFormulario(PapelDoFormularioDeTeste.Habilitacao)
            .Condicional([condicao]).Criar().Value!;
        RegraDeComprovacao regra = RegraDeComprovacao.CriarRegraDeDocumento(segundo, 1).Value!;
        CadastroALer cadastro = await _cenario.ConvocarAsync(_cenario.Processo.Publicar([_cenario.Etapa], _doVinculo, regra));
        _cenario.EnviarFormulario(cadastro, _doVinculo.DocumentoExigido!.FormularioCodigo.Valor);
        _cenario.EnviarHabilitacao(cadastro, vinculo: new(true, DateTimeOffset.UnixEpoch));

        ItensDoCadastro obtido = await _cenario.ListarItensAsync(cadastro);

        ItemDoCadastroDto primeiroItem = DoVinculo(obtido);
        ItemDoCadastroDto segundoItem = obtido.Itens.Single(item => item.Exigencia.Id == segundo.Id);
        (primeiroItem.Indefinida, primeiroItem.Dispensada, primeiroItem.VinculoNaoVerificado).Should().Be((true, false, true));
        (segundoItem.Indefinida, segundoItem.Dispensada, segundoItem.VinculoNaoVerificado).Should().Be((false, false, false));
    }

    [Fact(DisplayName = "Com um só formulário enviado com vínculo, o documento é pedido")]
    public async Task UmFormularioComVinculo_DocumentoContinuaExigido()
    {
        CadastroALer cadastro = await _cenario.ConvocarAsync(_cenario.Processo.Publicar([_cenario.Etapa], _doVinculo));
        _cenario.EnviarFormulario(cadastro, _doVinculo.DocumentoExigido!.FormularioCodigo.Valor, new(true, DateTimeOffset.UnixEpoch));

        ItemDoCadastroDto item = DoVinculo(await _cenario.ListarItensAsync(cadastro));

        (item.Indefinida, item.Dispensada, item.VinculoNaoVerificado).Should().Be((false, false, false));
    }

    [Fact(DisplayName = "Sem resposta gravada o documento fica indefinido, nunca dispensado, com o aviso, e continua pedindo decisão")]
    public async Task SemResposta_Indefinido()
    {
        ItensDoCadastro obtido = await ListarAsync(possuiVinculo: null);

        ItemDoCadastroDto item = DoVinculo(obtido);
        (item.Indefinida, item.Dispensada, item.VinculoNaoVerificado, item.ItemId.HasValue).Should().Be((true, false, true, true));
        obtido.Itens.Single(outro => outro != item).VinculoNaoVerificado.Should().BeFalse();
        Parecer(obtido, naoAceitar: null).Errors.Should().Contain(static recusa => recusa.Error.Code == ParecerDaBancaErrorCodes.AceiteSemDocumento);
    }

    [Fact(DisplayName = "O vínculo gravado só em outra convocação não vale nesta: o documento fica indefinido, com o aviso")]
    public async Task RespostaDeOutraConvocacao_Indefinido()
    {
        Guid versao = _cenario.Processo.Publicar([_cenario.Etapa], _deTodos, _doVinculo);
        _cenario.EnviarHabilitacao(await _cenario.ConvocarAsync(versao), vinculo: new(false, DateTimeOffset.UnixEpoch));

        ItemDoCadastroDto item = DoVinculo(await _cenario.ListarItensAsync(await _cenario.ConvocarAsync(versao)));

        (item.Indefinida, item.Dispensada, item.VinculoNaoVerificado).Should().Be((true, false, true));
    }

    [Theory(DisplayName = "Na pré-análise o documento também segue o vínculo que o comprovante guardou")]
    [InlineData(true, 1)]
    [InlineData(false, 0)]
    public async Task PreAnalise_SegueOVinculo(bool possuiVinculo, int documentos)
    {
        CenarioDosDocumentosDoCadastro cenario = new(tipo: TipoDeBanca.PreAnaliseDocumental);
        RegraDeComprovacao doVinculo = Exigir(cenario.Etapa.Id, ClassificacaoDeProtecao.Pessoal, (ExigenciasDoVinculoAtivo.CodigoDoDado, true));
        CadastroALer cadastro = await cenario.ConvocarAsync(cenario.Processo.Publicar([cenario.Etapa], doVinculo));
        cenario.EnviarHabilitacao(cadastro, vinculo: new(possuiVinculo, DateTimeOffset.UnixEpoch));

        (await cenario.ListarItensAsync(cadastro)).Itens.Should().HaveCount(documentos);
    }

    [Fact(DisplayName = "O documento indefinido por outra resposta não leva o aviso do vínculo")]
    public async Task IndefinidoPorOutraResposta_SemAviso()
    {
        RegraDeComprovacao daRenda = Exigir(_cenario.Etapa.Id, ClassificacaoDeProtecao.Pessoal, (CenarioDosDadosAnalisados.RendaDeclarada, "BAIXA"));
        CadastroALer cadastro = await _cenario.ConvocarAsync(_cenario.Processo.Publicar([_cenario.Etapa], daRenda));

        ItemDoCadastroDto item = (await _cenario.ListarItensAsync(cadastro)).Itens.Should().ContainSingle().Subject;

        (item.Indefinida, item.VinculoNaoVerificado).Should().Be((true, false));
    }

    [Theory(DisplayName = "O que a banca recebe não traz o vínculo da pessoa: só se ele foi verificado, no documento que depende dele")]
    [InlineData(true)]
    [InlineData(false)]
    [InlineData(null)]
    public async Task Resposta_NaoTrazOVinculo(bool? possuiVinculo)
    {
        CadastroALer cadastro = await ConvocarAsync(possuiVinculo, entregarODoVinculo: false);

        string recebido = JsonSerializer.Serialize(new
        {
            (await _cenario.ListarItensAsync(cadastro)).Itens,
            Declarados = await _cenario.ListarDeclaradosAsync(cadastro),
            Calculados = await _cenario.ListarCalculadosAsync(cadastro),
        });

        recebido.Should().NotContain(ExigenciasDoVinculoAtivo.CodigoDoDado).And.NotContain("PossuiVinculo");
    }

    private async Task<ItensDoCadastro> ListarAsync(bool? possuiVinculo, bool entregarODoVinculo = false) =>
        await _cenario.ListarItensAsync(await ConvocarAsync(possuiVinculo, entregarODoVinculo));

    private async Task<CadastroALer> ConvocarAsync(bool? possuiVinculo, bool entregarODoVinculo)
    {
        CadastroALer cadastro = await _cenario.ConvocarAsync(_cenario.Processo.Publicar([_cenario.Etapa], _deTodos, _doVinculo));
        CenarioDosDocumentosDoCadastro.Envio envio = _cenario.EnviarHabilitacao(
            cadastro, vinculo: possuiVinculo is { } possui ? new(possui, DateTimeOffset.UnixEpoch) : null);
        _cenario.Entregar(envio, _deTodos);
        if (entregarODoVinculo) _cenario.Entregar(envio, _doVinculo);
        return cadastro;
    }

    private ItemDoCadastroDto DoVinculo(ItensDoCadastro obtido) =>
        obtido.Itens.Single(item => item.Exigencia.Id == _doVinculo.DocumentoExigido!.Id);

    private static Result<ParecerConferido> Parecer(ItensDoCadastro obtido, Guid? naoAceitar)
    {
        DecisaoInformada[] decisoes = [.. obtido.Analise.ADecidir.Select(item => item.ItemId == naoAceitar
            ? new DecisaoInformada(item.ItemId, "NAO_ACEITO", Desfavoravel.Id, "Faltou o documento.", null, null, null)
            : new DecisaoInformada(item.ItemId, "ACEITO", null, null, null, null, null))];
        ParecerInformado parecer = naoAceitar is null
            ? new(Favoravel.Id, "Os documentos atendem ao edital.", decisoes, [])
            : new(null, null, decisoes, []);
        return ParecerConferido.Conferir(parecer, obtido.Analise, obtido.ItensSemAcesso(), [Favoravel, Desfavoravel], []);
    }
}
