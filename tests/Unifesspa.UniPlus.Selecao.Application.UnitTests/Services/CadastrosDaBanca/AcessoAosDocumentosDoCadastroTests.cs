namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.CadastrosDaBanca;

using AwesomeAssertions;

using NSubstitute;
using NSubstitute.ExceptionExtensions;

using Unifesspa.UniPlus.Authorization.Contracts;
using Unifesspa.UniPlus.Authorization.Projecao;
using Unifesspa.UniPlus.Kernel.Domain.Enums;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Permissoes;
using Unifesspa.UniPlus.Selecao.Application.Services.CadastrosDaBanca;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.DadosDaEtapa;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static Unifesspa.UniPlus.Testes.Compartilhado.ExigenciaDaEtapaDeTeste;

/// <summary>O acesso aos documentos: decide-se pelas classes da configuração, registra-se, e só então se lê.</summary>
public sealed class AcessoAosDocumentosDoCadastroTests
{
    private readonly CenarioDosDocumentosDoCadastro _cenario = new();

    [Fact(DisplayName = "O acesso é registrado antes de ler a inscrição, os envios, os documentos e as respostas")]
    public async Task Obter_RegistraAntesDeLer()
    {
        CadastroALer cadastro = await ConvocarComDocumentoSensivelAsync();
        List<string> ordem = [];
        _cenario.Verificador.WhenForAnyArgs(v => v.RegistrarParaCadaAsync(default!, default!, default!, default, default)).Do(_ => ordem.Add("registro"));
        _cenario.Processo.Inscricoes.WhenForAnyArgs(i => i.ObterResumosAsync(default, default!, default!, default)).Do(_ => ordem.Add("inscrição"));
        _cenario.Envios.WhenForAnyArgs(e => e.ListarAsync(default!, default)).Do(_ => ordem.Add("envios"));
        _cenario.Envios.WhenForAnyArgs(e => e.ListarDocumentosAsync(default!, default!, default)).Do(_ => ordem.Add("documentos"));
        _cenario.Processo.Respostas.WhenForAnyArgs(r => r.LerDosEnviosAsync(default!, default!, default)).Do(_ => ordem.Add("respostas"));

        await _cenario.ObterAsync(cadastro);

        ordem.Should().Equal("registro", "inscrição", "envios", "documentos", "respostas");
    }

    [Fact(DisplayName = "A falha do registro interrompe a operação sem ler nada")]
    public async Task Obter_FalhaDoRegistro_NaoLe()
    {
        CadastroALer cadastro = await ConvocarComDocumentoSensivelAsync();
        _cenario.Verificador.RegistrarParaCadaAsync(default!, default!, default!, default, default).ThrowsAsyncForAnyArgs(new InvalidOperationException("registro"));

        await FluentActions.Awaiting(() => _cenario.TentarObterAsync(cadastro)).Should().ThrowAsync<InvalidOperationException>().WithMessage("registro");

        await _cenario.Processo.Inscricoes.DidNotReceiveWithAnyArgs().ObterResumosAsync(default, default!, default!, default);
        _cenario.Envios.ReceivedCalls().Should().BeEmpty();
        _cenario.Convocacoes.ReceivedCalls().Should().BeEmpty();
        _cenario.Processo.Respostas.ReceivedCalls().Should().BeEmpty();
    }

    [Fact(DisplayName = "A permissão da banca abre o documento sensível, e a requisição guarda as classes do documento e do dado")]
    public async Task Obter_DocumentoSensivel_ComAPermissaoDaBanca()
    {
        CadastroALer cadastro = await ConvocarComDocumentoSensivelAsync();

        DocumentoDoCadastro documento = (await _cenario.ObterAsync(cadastro)).Documentos.Single();

        (documento.ConteudoPrecisaSerJulgado, documento.AcessoPermitido, documento.SemAcesso).Should().Be((true, true, false));
        _cenario.Requisicao.Received(1).Guardar(Arg.Is<DecisoesDaProjecao>(decisoes => decisoes.Permite(NaturezaDoItem.Arquivo, ClassificacaoDeProtecao.Sensivel)
            && decisoes.Permite(NaturezaDoItem.Dado, ClassificacaoDeProtecao.Pessoal) && !decisoes.Permite(NaturezaDoItem.Dado, ClassificacaoDeProtecao.Sensivel)));
    }

    [Fact(DisplayName = "Sem a classe permitida, o documento entregue fica indicado sem acesso, e o não entregue não")]
    public void Documento_ClasseNaoPermitida_SemAcesso()
    {
        DocumentoExigido exigencia = Exigir(_cenario.Etapa.Id, ClassificacaoDeProtecao.Sensivel).DocumentoExigido!;
        bool permitido = AcessoAoConteudoDoCadastro.PermiteOArquivo(DecisoesDaProjecao.Vazia, exigencia);
        DocumentoDoCadastro naoEntregue = new(exigencia, null, null, false, permitido, [], null);

        permitido.Should().BeFalse();
        naoEntregue.SemAcesso.Should().BeFalse();
        (naoEntregue with { Arquivos = [new(Guid.CreateVersion7(), "Arquivo 1", FormatoPermitido.Pdf, 1, new string('0', 64))] }).SemAcesso.Should().BeTrue();
    }

    [Fact(DisplayName = "Duas convocações da mesma inscrição têm um só registro de acesso, com a permissão de avaliar")]
    public async Task Obter_MesmaInscricaoDuasVezes_RegistraUmaVez()
    {
        CadastroALer primeira = await ConvocarComDocumentoSensivelAsync();
        CadastroALer segunda = await _cenario.ConvocarAsync(primeira.Cadastro.Versao.VersaoConfiguracaoId);

        (await _cenario.TentarObterAsync(primeira, segunda)).Value.Should().HaveCount(2);

        string avaliar = PermissaoSelecao.AvaliacoesAvaliar.Codigo;
        await _cenario.Verificador.Received(1).RegistrarParaCadaAsync(Arg.Is<DecisaoPermitida>(decisao => decisao.Requisito.Permissao == avaliar),
            ResourceTiposSelecao.AvaliacaoDaInscricao, Arg.Is<IReadOnlyCollection<Guid>>(ids => ids.Single() == _cenario.Processo.InscricaoId), true, Arg.Any<CancellationToken>());
    }

    [Fact(DisplayName = "O cadastro lido sempre tem o acesso registrado, ainda que a etapa não peça documento nem dado")]
    public async Task Obter_SemClassePedida_RegistraDoMesmoJeito()
    {
        CadastroALer cadastro = await _cenario.ConvocarAsync(_cenario.Processo.Publicar([_cenario.Etapa]));

        (await _cenario.ObterAsync(cadastro)).Documentos.Should().BeEmpty();

        await _cenario.Verificador.Received(1).RegistrarParaCadaAsync(Arg.Any<DecisaoPermitida>(), ResourceTiposSelecao.AvaliacaoDaInscricao,
            Arg.Is<IReadOnlyCollection<Guid>>(ids => ids.Single() == _cenario.Processo.InscricaoId), true, Arg.Any<CancellationToken>());
    }

    [Theory(DisplayName = "O dado que a versão não classifica conta como sensível, e a modalidade da convocação não é dado da pessoa")]
    [InlineData("DADO_SEM_CLASSE", true)]
    [InlineData(BancasDaChamadaDeTeste.ModalidadeDaConvocacao, false)]
    public async Task Obter_DadoSemClasse_ContaComoSensivel(string dado, bool sensivel)
    {
        CadastroALer cadastro = await _cenario.ConvocarAsync(
            _cenario.Processo.Publicar([_cenario.Etapa], Exigir(_cenario.Etapa.Id, ClassificacaoDeProtecao.Pessoal, (dado, "SIM"))));

        await _cenario.ObterAsync(cadastro);

        _cenario.Requisicao.Received(1).Guardar(Arg.Is<DecisoesDaProjecao>(decisoes =>
            decisoes.Permite(NaturezaDoItem.Dado, ClassificacaoDeProtecao.Sensivel) == sensivel));
    }

    [Fact(DisplayName = "A falha da apuração é devolvida, e nenhum cadastro sai incompleto")]
    public async Task Obter_FalhaDaApuracao_DevolveAFalha()
    {
        CadastroALer cadastro = await ConvocarComDocumentoSensivelAsync();
        DomainError falha = new("uniplus.teste.fuso_indisponivel", "O fuso institucional não está disponível.");
        _cenario.Processo.Fuso.Resolver().Returns(Result<TimeZoneInfo>.Failure(falha));

        Result<IReadOnlyDictionary<Guid, DocumentosEDadosDoCadastro>> obtidos = await _cenario.TentarObterAsync(cadastro);

        obtidos.Error.Should().Be(falha);
    }

    [Fact(DisplayName = "Sem cadastro não há registro nem leitura, e mais de cem é erro de quem chama")]
    public async Task Obter_QuantidadeDeCadastros()
    {
        CadastroALer cadastro = await ConvocarComDocumentoSensivelAsync();

        (await _cenario.TentarObterAsync()).Value.Should().BeEmpty();
        await FluentActions.Awaiting(() => _cenario.TentarObterAsync([.. Enumerable.Repeat(cadastro, 101)])).Should().ThrowAsync<ArgumentOutOfRangeException>();

        await _cenario.Verificador.DidNotReceiveWithAnyArgs().RegistrarParaCadaAsync(default!, default!, default!, default, default);
    }

    /// <summary>Um cadastro com um documento sensível entregue, que se aplica a quem estudou em escola pública.</summary>
    private async Task<CadastroALer> ConvocarComDocumentoSensivelAsync()
    {
        RegraDeComprovacao laudo = Exigir(_cenario.Etapa.Id, ClassificacaoDeProtecao.Sensivel, (CenarioDosDadosAnalisados.Escola, "PUBLICA"));
        _cenario.Processo.Responder(CenarioDosDadosAnalisados.Escola, "PUBLICA");
        CadastroALer cadastro = await _cenario.ConvocarAsync(_cenario.Processo.Publicar([_cenario.Etapa], laudo));
        _cenario.Entregar(_cenario.EnviarHabilitacao(cadastro), laudo);
        return cadastro;
    }
}
