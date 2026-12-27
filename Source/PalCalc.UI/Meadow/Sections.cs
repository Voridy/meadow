using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Markup;

namespace Meadow;
internal static partial class UI {
    // Keep WPF's expansion state, keyboard support and lazy Expanded callbacks.
    // Both the title and a long expedition name can wrap at the minimum width.
    static readonly ControlTemplate sectionTemplate=(ControlTemplate)XamlReader.Parse("""
    <ControlTemplate xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation"
                     xmlns:x="http://schemas.microsoft.com/winfx/2006/xaml" TargetType="Expander">
      <StackPanel>
        <ToggleButton x:Name="HeaderSite" Cursor="Hand" FocusVisualStyle="{x:Null}"
                      IsChecked="{Binding IsExpanded,RelativeSource={RelativeSource TemplatedParent},Mode=TwoWay}"
                      Content="{TemplateBinding Header}" AutomationProperties.Name="{Binding Header,RelativeSource={RelativeSource TemplatedParent}}">
          <ToggleButton.Template>
            <ControlTemplate TargetType="ToggleButton">
              <Border x:Name="Panel" Background="#10181F" CornerRadius="9" BorderBrush="#314652"
                      BorderThickness="1" MinHeight="38" Padding="11,8">
                <DockPanel VerticalAlignment="Center">
                  <Path x:Name="Arrow" Data="M0,0 L5,5 10,0" Stroke="#97ADBF" StrokeThickness="1.6"
                        DockPanel.Dock="Right" VerticalAlignment="Center" Margin="10,0,2,0" />
                  <TextBlock Text="{TemplateBinding Content}" TextWrapping="Wrap"
                             Foreground="#F2F7FB" FontSize="14" FontWeight="SemiBold" />
                </DockPanel>
              </Border>
              <ControlTemplate.Triggers>
                <Trigger Property="IsChecked" Value="True">
                  <Setter TargetName="Arrow" Property="Data" Value="M0,5 L5,0 10,5"/>
                  <Setter TargetName="Arrow" Property="Stroke" Value="#47F887"/>
                  <Setter TargetName="Panel" Property="Background" Value="#153830"/>
                  <Setter TargetName="Panel" Property="BorderBrush" Value="#337952"/>
                </Trigger>
                <Trigger Property="IsMouseOver" Value="True"><Setter TargetName="Panel" Property="BorderBrush" Value="#47F887"/></Trigger>
                <Trigger Property="IsKeyboardFocused" Value="True"><Setter TargetName="Panel" Property="BorderBrush" Value="#92BBFF"/></Trigger>
              </ControlTemplate.Triggers>
            </ControlTemplate>
          </ToggleButton.Template>
        </ToggleButton>
        <ContentPresenter x:Name="Body" ContentSource="Content" Visibility="Collapsed" Margin="1,6,1,0"/>
      </StackPanel>
      <ControlTemplate.Triggers>
        <Trigger Property="IsExpanded" Value="True"><Setter TargetName="Body" Property="Visibility" Value="Visible"/></Trigger>
      </ControlTemplate.Triggers>
    </ControlTemplate>
    """);
    public static Expander ExpandArea(string name,UIElement content,bool open=false){
        var panel=new Expander{Template=sectionTemplate,Header=name,Foreground=B(Ink),Content=content,IsExpanded=open};
        AutomationProperties.SetName(panel,name);
        return panel.Sp(0,7,0,6);
    }
}
